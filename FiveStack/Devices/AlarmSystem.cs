using FiveStack.Alarms;
using FiveStack.Messaging;
using FiveStack.Simulation;

namespace FiveStack.Devices;

public sealed class AlarmSystem : IControllableDevice
{
    public const string Id = "AlarmSystem";
    public const string Unit = "%";
    public const double AlarmBelow = 20;
    private readonly IInputSource _input;
    private readonly IMessageBus _bus;
    private readonly IAlarmActions _actions;
    private readonly IDisposable _commandSubscription;
    private readonly object _lock = new();
    private long _updateSequence;
    private InputSample? _latestSample;
    private LocalAlarmState _alarm = LocalAlarmState.Unknown;
    private double? _lastValidValue;
    private DateTime? _lastValidTimestampUtc;

    public AlarmSystem(IInputSource input, IMessageBus bus, IAlarmActions actions)
    {
        ArgumentNullException.ThrowIfNull(input);
        ArgumentNullException.ThrowIfNull(bus);
        ArgumentNullException.ThrowIfNull(actions);
        _input = input; _bus = bus; _actions = actions;
        _commandSubscription = bus.Subscribe<ControlCommand>(OnCommand);
    }

    public string DeviceId => Id;
    public string ControlState => _actions.Summary.ToString();
    public LocalAlarmState LocalAlarmState { get { lock (_lock) { return _alarm; } } }
    public double? LastValidValue { get { lock (_lock) { return _lastValidValue; } } }
    public DateTime? LastValidTimestampUtc { get { lock (_lock) { return _lastValidTimestampUtc; } } }

    public void Poll()
    {
        var sample = _input.ReadNext(Id);
        bool valid = sample.DeviceId == Id && sample.Unit == Unit
            && sample.OperatingStatus == OperatingStatus.Online && sample.Value is double value
            && double.IsFinite(value) && value is >= 0 and <= 100;
        var status = sample.OperatingStatus;
        if (sample.DeviceId != Id || sample.Unit != Unit || (!valid && status == OperatingStatus.Online))
            status = OperatingStatus.Fault;
        TelemetryRecord record;
        lock (_lock)
        {
            _latestSample = sample with { DeviceId = Id, Unit = Unit,
                Value = valid ? sample.Value : null, OperatingStatus = status };
            _alarm = valid ? (sample.Value < AlarmBelow ? LocalAlarmState.Alarm : LocalAlarmState.Normal)
                : LocalAlarmState.Unknown;
            if (valid) { _lastValidValue = sample.Value; _lastValidTimestampUtc = sample.TimestampUtc; }
            record = BuildTelemetry();
        }
        List<Exception> errors = new();
        Publish(record, errors);
        // Our own signal-health telemetry may raise/clear a retained condition. Refresh
        // afterward so the controller's latest record has the resulting summary.
        if (record.ControlState != ControlState)
        {
            lock (_lock) { record = BuildTelemetry(); }
            Publish(record, errors);
        }
        if (errors.Count > 0) throw new AggregateException(errors).Flatten();
    }

    private void OnCommand(ControlCommand command)
    {
        if (command.DeviceId != Id) return;
        string reason = "";
        lock (_lock)
        {
            if (command.Action is not ("Acknowledge" or "Reset")) reason = "Only Acknowledge and Reset are supported.";
            else if (command.Payload is not null) reason = "Acknowledge and Reset do not accept a payload.";
            else if (_latestSample is null) reason = "AlarmSystem has not reported a reading yet.";
            else if (_latestSample.OperatingStatus != OperatingStatus.Online)
                reason = "AlarmSystem is Offline or in Fault.";
        }
        var outcome = reason.Length > 0 ? new AlarmActionResult(false, reason)
            : command.Action == "Acknowledge" ? _actions.Acknowledge() : _actions.Reset();
        TelemetryRecord? telemetry = null;
        lock (_lock)
        {
            if (outcome.Accepted) telemetry = BuildTelemetry();
        }
        var result = new CommandResult
        {
            Source = Id, DeviceId = Id, CommandId = command.CommandId, Action = command.Action,
            Accepted = outcome.Accepted, Reason = outcome.Reason, ControlState = ControlState
        };
        List<Exception> errors = outcome.DeliveryErrors?.ToList() ?? new();
        Publish(result, errors);
        if (telemetry is not null) Publish(telemetry, errors);
        if (errors.Count > 0) throw new AggregateException(errors).Flatten();
    }

    private TelemetryRecord BuildTelemetry() => new()
    {
        UpdateSequence = ++_updateSequence,
        Source = Id, DeviceId = Id, TimestampUtc = _latestSample!.TimestampUtc,
        Value = _latestSample.Value, Unit = Unit, OperatingStatus = _latestSample.OperatingStatus,
        Reason = _latestSample.Error,
        LocalAlarmState = _alarm, ControlState = ControlState
    };

    private void Publish<T>(T message, List<Exception> errors) where T : Message
    {
        try { _bus.Publish(message); }
        catch (Exception error) { errors.Add(error); }
    }

    public void Dispose() => _commandSubscription.Dispose();
}
