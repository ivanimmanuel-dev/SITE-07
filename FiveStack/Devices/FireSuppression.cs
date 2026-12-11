using FiveStack.Messaging;
using FiveStack.Simulation;

namespace FiveStack.Devices;

public sealed class FireSuppression : IControllableDevice
{
    public const string Id = "FireSuppression";
    public const string Unit = "%";
    public const double AlarmBelow = 20.0;

    private readonly IInputSource _input;
    private readonly IMessageBus _bus;
    private readonly IDisposable _commandSubscription;
    private readonly object _lock = new();
    private long _updateSequence;

    private string _controlState = "Disarmed";
    private LocalAlarmState _alarm = LocalAlarmState.Unknown;
    private double? _lastValidValue;
    private DateTime? _lastValidTimestampUtc;
    private InputSample? _latestSample;

    public FireSuppression(IInputSource input, IMessageBus bus)
    {
        ArgumentNullException.ThrowIfNull(input);
        ArgumentNullException.ThrowIfNull(bus);

        _input = input;
        _bus = bus;
        _commandSubscription = bus.Subscribe<ControlCommand>(OnCommand);
    }

    public string DeviceId => Id;

    public string ControlState
    {
        get { lock (_lock) { return _controlState; } }
    }

    public LocalAlarmState LocalAlarmState
    {
        get { lock (_lock) { return _alarm; } }
    }

    public double? LastValidValue
    {
        get { lock (_lock) { return _lastValidValue; } }
    }

    public DateTime? LastValidTimestampUtc
    {
        get { lock (_lock) { return _lastValidTimestampUtc; } }
    }

    public void Poll()
    {
        var sample = _input.ReadNext(Id);

        bool valid = sample.DeviceId == Id
            && sample.Unit == Unit
            && sample.OperatingStatus == OperatingStatus.Online
            && sample.Value is double value
            && double.IsFinite(value)
            && value is >= 0 and <= 100;

        var status = sample.OperatingStatus;

        if (sample.DeviceId != Id || sample.Unit != Unit
            || (!valid && status == OperatingStatus.Online))
        {
            status = OperatingStatus.Fault;
        }

        TelemetryRecord telemetry;

        lock (_lock)
        {
            _latestSample = sample with
            {
                DeviceId = Id,
                Unit = Unit,
                Value = valid ? sample.Value : null,
                OperatingStatus = status
            };

            if (valid)
            {
                _lastValidValue = sample.Value;
                _lastValidTimestampUtc = sample.TimestampUtc;
                _alarm = sample.Value < AlarmBelow
                    ? LocalAlarmState.Alarm
                    : LocalAlarmState.Normal;
            }
            else
            {
                _alarm = LocalAlarmState.Unknown;
            }

            telemetry = BuildTelemetry(_latestSample);
        }

        _bus.Publish(telemetry);
    }

    private void OnCommand(ControlCommand command)
    {
        if (command.DeviceId != Id)
        {
            return;
        }

        CommandResult result;
        TelemetryRecord? telemetry = null;

        lock (_lock)
        {
            string reason = "";

            if (command.Action != "Arm" && command.Action != "Activate")
            {
                reason = $"{command.Action} is not supported by {Id}.";
            }
            else if (command.Payload is not null)
            {
                reason = "Arm and Activate do not accept a value payload. Confirm activation in the HMI before sending.";
            }
            else if (_latestSample is null)
            {
                reason = "The suppression system has not reported a reading yet.";
            }
            else if (_latestSample.OperatingStatus != OperatingStatus.Online)
            {
                reason = "The suppression system is Offline or in Fault.";
            }

            if (reason.Length == 0 && _controlState == "Activated")
            {
                reason = "Activated suppression cannot be armed or activated again until restart.";
            }
            else if (reason.Length == 0 && command.Action == "Activate" && _controlState != "Armed")
            {
                reason = "Suppression must be Armed before activation.";
            }

            bool accepted = reason.Length == 0;

            if (accepted)
            {
                _controlState = command.Action == "Arm"
                    ? "Armed"
                    : "Activated";

                telemetry = BuildTelemetry(_latestSample!);
            }

            result = new CommandResult
            {
                Source = Id,
                DeviceId = Id,
                CommandId = command.CommandId,
                Action = command.Action,
                Accepted = accepted,
                Reason = reason,
                ControlState = _controlState
            };
        }

        // Attempt both publications even if a subscriber throws.
        List<Exception> errors = new();

        try
        {
            _bus.Publish(result);
        }
        catch (Exception error)
        {
            errors.Add(error);
        }

        if (telemetry is not null)
        {
            try
            {
                _bus.Publish(telemetry);
            }
            catch (Exception error)
            {
                errors.Add(error);
            }
        }

        if (errors.Count > 0)
        {
            throw new AggregateException(errors).Flatten();
        }
    }

    private TelemetryRecord BuildTelemetry(InputSample sample) => new()
    {
        UpdateSequence = ++_updateSequence,
        Source = Id,
        DeviceId = Id,
        TimestampUtc = sample.TimestampUtc,
        Value = sample.Value,
        Unit = Unit,
        OperatingStatus = sample.OperatingStatus,
        Reason = sample.Error,
        LocalAlarmState = _alarm,
        ControlState = _controlState
    };

    public void Dispose()
    {
        _commandSubscription.Dispose();
    }
}