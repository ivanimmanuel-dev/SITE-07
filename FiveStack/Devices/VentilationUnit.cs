using FiveStack.Messaging;
using FiveStack.Simulation;

namespace FiveStack.Devices;

public sealed class VentilationUnit : IControllableDevice
{
    public const string Id = "VentilationUnit";
    public const string Unit = "%";
    public const string AirQualityId = "AirQualitySensor";
    public const double AlarmBelow = 20.0;
    public const int InitialSpeed = 30;

    private readonly IInputSource _input;
    private readonly IMessageBus _bus;
    private readonly object _lock = new();
    private readonly IDisposable _commandSubscription;
    private readonly IDisposable _airQualitySubscription;

    private IVentilationStrategy _strategy = new ManualVentilationStrategy();
    private int _speed = InitialSpeed;
    private double? _airQuality;          // latest valid air-quality reading, null when none
    private bool _available;              // true only while the latest fan-health sample is valid and Online
    private LocalAlarmState _alarm = LocalAlarmState.Unknown;
    private double? _lastValidValue;
    private DateTime? _lastValidTimestampUtc;

    // The latest sample as it was polled. Telemetry sent after a command or an air-quality
    // change repeats it, so the reading, status and time always describe a real sample.
    private bool _hasSample;
    private double? _sampleValue;
    private OperatingStatus _sampleStatus = OperatingStatus.Online;
    private DateTime _sampleTimestampUtc;
    private string? _sampleError;

    public VentilationUnit(IInputSource input, IMessageBus bus)
    {
        ArgumentNullException.ThrowIfNull(input);
        ArgumentNullException.ThrowIfNull(bus);
        _input = input;
        _bus = bus;
        _commandSubscription = bus.Subscribe<ControlCommand>(OnCommand);
        _airQualitySubscription = bus.Subscribe<TelemetryRecord>(OnAirQuality);
    }

    public string DeviceId => Id;
    public LocalAlarmState LocalAlarmState { get { lock (_lock) { return _alarm; } } }
    public double? LastValidValue { get { lock (_lock) { return _lastValidValue; } } }
    public DateTime? LastValidTimestampUtc { get { lock (_lock) { return _lastValidTimestampUtc; } } }
    public string ControlState { get { lock (_lock) { return BuildControlState(); } } }

    public void Poll()
    {
        var sample = _input.ReadNext(Id);

        // The reader checks Online values, but never trust an Online sample without a value in range.
        bool valid = sample.OperatingStatus == OperatingStatus.Online
            && sample.Value is double value
            && double.IsFinite(value)
            && value is >= 0 and <= 100;
        var status = sample.OperatingStatus;
        if (!valid && status == OperatingStatus.Online)
        {
            status = OperatingStatus.Fault;
        }

        TelemetryRecord telemetry;
        lock (_lock)
        {
            _available = valid;
            if (valid)
            {
                _lastValidValue = sample.Value;
                _lastValidTimestampUtc = sample.TimestampUtc;
                _alarm = sample.Value < AlarmBelow ? LocalAlarmState.Alarm : LocalAlarmState.Normal;
            }
            else
            {
                _alarm = LocalAlarmState.Unknown;
            }
            _hasSample = true;
            _sampleValue = valid ? sample.Value : null;
            _sampleStatus = status;
            _sampleTimestampUtc = sample.TimestampUtc;
            _sampleError = sample.Error;
            telemetry = BuildTelemetry(_sampleValue, _sampleStatus, _sampleTimestampUtc);
        }

        _bus.Publish(telemetry);
    }

    public void Dispose()
    {
        _commandSubscription.Dispose();
        _airQualitySubscription.Dispose();
    }

    private void OnCommand(ControlCommand command)
    {
        // The bus delivers every command to every subscriber, so ignore the ones for other devices.
        if (command.DeviceId != Id)
        {
            return;
        }

        CommandResult result;
        TelemetryRecord? telemetry = null;
        lock (_lock)
        {
            result = Handle(command);
            if (result.Accepted)
            {
                telemetry = BuildLatestTelemetry();
            }
        }

        // The setting has already changed, so send the telemetry even if a result subscriber
        // throws, then report every error together.
        List<Exception>? errors = null;
        PublishCollectingErrors(result, ref errors);
        if (telemetry != null)
        {
            PublishCollectingErrors(telemetry, ref errors);
        }

        if (errors != null)
        {
            throw new AggregateException(errors).Flatten();
        }
    }

    private void PublishCollectingErrors<T>(T message, ref List<Exception>? errors) where T : Message
    {
        try
        {
            _bus.Publish(message);
        }
        catch (Exception error)
        {
            (errors ??= new List<Exception>()).Add(error);
        }
    }

    private CommandResult Handle(ControlCommand command)
    {
        if (command.Action != "SetSpeed" && command.Action != "SetMode")
        {
            return Reject(command, $"{command.Action} is not supported by {Id}.");
        }
        // Until the first valid fan sample there is no real state to report, so an accepted
        // command could not publish honest telemetry (REQ-FUN-018). Reject it instead.
        if (!_hasSample)
        {
            return Reject(command, $"{Id} has not reported a valid fan reading yet, so it cannot be controlled.");
        }
        if (!_available)
        {
            return Reject(command, $"{Id} is Offline or in Fault, so it cannot be controlled.");
        }

        return command.Action == "SetSpeed" ? SetSpeed(command) : SetMode(command);
    }

    private CommandResult SetSpeed(ControlCommand command)
    {
        if (_strategy.NeedsAirQuality)
        {
            return Reject(command, "Speed can only be set in Manual mode.");
        }
        if (!TryGetWholeNumber(command.Payload, out int speed))
        {
            return Reject(command, "Speed must be a whole number from 0 to 100.");
        }
        if (speed is < 0 or > 100)
        {
            return Reject(command, "Speed must be between 0 and 100 percent.");
        }

        _speed = speed;
        return Accept(command);
    }

    private CommandResult SetMode(ControlCommand command)
    {
        switch (command.Payload as string)
        {
            case "Manual":
                _strategy = new ManualVentilationStrategy();
                return Accept(command);
            case "Automatic":
                if (_airQuality is null)
                {
                    return Reject(command, "Automatic mode needs a valid Online air-quality reading.");
                }
                _strategy = new AutomaticVentilationStrategy();
                _speed = _strategy.SelectSpeed(_speed, _airQuality);
                return Accept(command);
            default:
                return Reject(command, "Mode must be Manual or Automatic.");
        }
    }

    private void OnAirQuality(TelemetryRecord record)
    {
        if (record.DeviceId != AirQualityId)
        {
            return;
        }

        bool valid = record.OperatingStatus == OperatingStatus.Online
            && record.Unit == "ppm"
            && record.Value is double ppm
            && double.IsFinite(ppm)
            && ppm >= 0;

        TelemetryRecord? telemetry = null;
        lock (_lock)
        {
            string before = BuildControlState();
            _airQuality = valid ? record.Value : null;
            if (_strategy.NeedsAirQuality)
            {
                _speed = _strategy.SelectSpeed(_speed, _airQuality);
            }

            // Publish when the speed or the Input unavailable flag changed.
            if (BuildControlState() != before)
            {
                telemetry = BuildLatestTelemetry();
            }
        }

        if (telemetry != null)
        {
            _bus.Publish(telemetry);
        }
    }

    // "Manual 45%", "Automatic 80%" or "Automatic 80%, Input unavailable".
    private string BuildControlState()
    {
        string state = $"{_strategy.Mode} {_speed}%";
        return _strategy.NeedsAirQuality && _airQuality is null ? state + ", Input unavailable" : state;
    }

    // Telemetry for a change that did not come from a poll. Null before the first poll,
    // when there is no real sample to report yet.
    private TelemetryRecord? BuildLatestTelemetry() =>
        _hasSample ? BuildTelemetry(_sampleValue, _sampleStatus, _sampleTimestampUtc) : null;

    private TelemetryRecord BuildTelemetry(double? value, OperatingStatus status, DateTime timestampUtc) => new()
    {
        Source = Id,
        DeviceId = Id,
        TimestampUtc = timestampUtc,
        Value = value,
        Unit = Unit,
        OperatingStatus = status,
        LocalAlarmState = _alarm,
        ControlState = BuildControlState(),
        Reason = _sampleError
    };

    private CommandResult Accept(ControlCommand command) => new()
    {
        Source = Id,
        DeviceId = Id,
        CommandId = command.CommandId,
        Action = command.Action,
        Accepted = true,
        ControlState = BuildControlState()
    };

    private CommandResult Reject(ControlCommand command, string reason) => new()
    {
        Source = Id,
        DeviceId = Id,
        CommandId = command.CommandId,
        Action = command.Action,
        Accepted = false,
        Reason = reason,
        ControlState = BuildControlState()
    };

    // Whole numbers only. A whole-valued double such as 45.0 is fine, 45.5 and text are not.
    private static bool TryGetWholeNumber(object? payload, out int number)
    {
        number = 0;
        switch (payload)
        {
            case int i:
                number = i;
                return true;
            case long l when l is >= int.MinValue and <= int.MaxValue:
                number = (int)l;
                return true;
            case short s:
                number = s;
                return true;
            case byte b:
                number = b;
                return true;
            case double d when double.IsFinite(d) && d == Math.Floor(d) && d is >= int.MinValue and <= int.MaxValue:
                number = (int)d;
                return true;
            default:
                return false;
        }
    }
}
