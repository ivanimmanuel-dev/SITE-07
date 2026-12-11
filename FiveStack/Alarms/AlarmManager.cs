using FiveStack.Messaging;

namespace FiveStack.Alarms;

public sealed class AlarmManager : IAlarmActions, IDisposable
{
    public const string ReadingCondition = "ReadingAlarm";
    public const string InputFaultCondition = "InputFault";
    private static readonly Dictionary<string, string> Units = new(StringComparer.Ordinal)
    {
        ["LabDoor"] = "%", ["VentilationUnit"] = "%", ["BackupGenerator"] = "%",
        ["EmergencyLighting"] = "%", ["FireSuppression"] = "%", ["AlarmSystem"] = "%",
        ["TemperatureSensor"] = "C", ["PressureSensor"] = "kPa", ["AirQualitySensor"] = "ppm"
    };

    private readonly IMessageBus _bus;
    private readonly IDisposable _subscription;
    private readonly object _lock = new();
    private readonly Dictionary<(string Device, string Condition), RetainedAlarm> _alarms = new();
    private readonly Dictionary<string, bool> _available = Units.Keys.ToDictionary(id => id, _ => false);
    private readonly Dictionary<string, long> _updateSequences = new();
    private bool _disposed;

    public AlarmManager(IMessageBus bus)
    {
        ArgumentNullException.ThrowIfNull(bus);
        _bus = bus;
        _subscription = bus.Subscribe<TelemetryRecord>(OnTelemetry);
    }

    public AlarmSummary Summary
    {
        get
        {
            lock (_lock)
            {
                if (_alarms.Count == 0) return AlarmSummary.Normal;
                if (_alarms.Values.Any(a => !a.Acknowledged)) return AlarmSummary.Active;
                return _alarms.Values.Any(a => a.ConditionActive)
                    ? AlarmSummary.Acknowledged : AlarmSummary.Cleared;
            }
        }
    }

    public IReadOnlyList<RetainedAlarm> GetAlarms()
    {
        lock (_lock) { return _alarms.Values.ToArray(); }
    }

    private void OnTelemetry(TelemetryRecord sample)
    {
        if (sample.DeviceId is null || !Units.TryGetValue(sample.DeviceId, out var unit)) return;
        bool valid = sample.OperatingStatus == OperatingStatus.Online
            && sample.Unit == unit && sample.Value is double value && double.IsFinite(value)
            && (unit == "C" || value >= 0) && (unit != "%" || value <= 100)
            && sample.LocalAlarmState is LocalAlarmState.Normal or LocalAlarmState.Alarm;
        List<AlarmEvent> events = new();
        lock (_lock)
        {
            if (_disposed) return;
            if (sample.UpdateSequence > 0)
            {
                if (_updateSequences.TryGetValue(sample.DeviceId, out var previous)
                    && sample.UpdateSequence <= previous)
                    return;
                _updateSequences[sample.DeviceId] = sample.UpdateSequence;
            }
            _available[sample.DeviceId] = valid;
            if (!valid)
            {
                SetCondition(sample, InputFaultCondition, true, events);
                // Unavailable input cannot prove that a previous reading alarm cleared.
            }
            else
            {
                SetCondition(sample, InputFaultCondition, false, events);
                SetCondition(sample, ReadingCondition, sample.LocalAlarmState == LocalAlarmState.Alarm, events);
            }
        }
        var errors = Publish(events);
        if (errors.Count > 0) throw new AggregateException(errors).Flatten();
    }

    private void SetCondition(TelemetryRecord sample, string condition, bool active, List<AlarmEvent> events)
    {
        var key = (sample.DeviceId!, condition);
        if (!_alarms.TryGetValue(key, out var previous))
        {
            if (!active) return;
            var raised = new RetainedAlarm(key.Item1, condition, true, false,
                sample.Value is double v && double.IsFinite(v) ? v : null, sample.Unit, sample.TimestampUtc);
            _alarms[key] = raised;
            events.Add(Event(raised, AlarmLifecycle.Raised));
            return;
        }
        if (active)
        {
            var next = previous with
            {
                ConditionActive = true,
                Acknowledged = previous.ConditionActive && previous.Acknowledged,
                Value = sample.Value is double v && double.IsFinite(v) ? v : null,
                Unit = sample.Unit, TimestampUtc = sample.TimestampUtc
            };
            _alarms[key] = next;
            if (!previous.ConditionActive) events.Add(Event(next, AlarmLifecycle.Raised));
        }
        else if (previous.ConditionActive)
        {
            // Preserve the abnormal reading so the retained alarm still explains its cause.
            var cleared = previous with { ConditionActive = false };
            _alarms[key] = cleared;
            events.Add(Event(cleared, AlarmLifecycle.ConditionCleared));
        }
    }

    public AlarmActionResult Acknowledge()
    {
        List<AlarmEvent> events = new();
        lock (_lock)
        {
            ObjectDisposedException.ThrowIf(_disposed, this);
            foreach (var pair in _alarms.ToArray())
            {
                if (pair.Value.Acknowledged) continue;
                var acknowledged = pair.Value with { Acknowledged = true };
                _alarms[pair.Key] = acknowledged;
                events.Add(Event(acknowledged, AlarmLifecycle.Acknowledged));
            }
        }
        return new(true, DeliveryErrors: Publish(events));
    }

    public AlarmActionResult Reset()
    {
        List<AlarmEvent> events;
        lock (_lock)
        {
            ObjectDisposedException.ThrowIf(_disposed, this);
            if (_alarms.Values.Any(a => a.ConditionActive))
                return new(false, "An alarm condition is still active.");
            if (_alarms.Values.Any(a => !a.Acknowledged))
                return new(false, "Acknowledge all retained alarms before Reset.");
            if (_available.Values.Any(available => !available))
                return new(false, "All nine source devices need valid Online readings before Reset.");
            events = _alarms.Values.Select(a => Event(a, AlarmLifecycle.Reset)).ToList();
            _alarms.Clear();
        }
        return new(true, DeliveryErrors: Publish(events));
    }

    private static AlarmEvent Event(RetainedAlarm alarm, AlarmLifecycle lifecycle) => new()
    {
        Source = nameof(AlarmManager), DeviceId = alarm.DeviceId, SourceDeviceId = alarm.DeviceId,
        ConditionId = alarm.ConditionId, ConditionActive = alarm.ConditionActive,
        Acknowledged = alarm.Acknowledged, Lifecycle = lifecycle
    };

    private List<Exception> Publish(IEnumerable<AlarmEvent> events)
    {
        List<Exception> errors = new();
        foreach (var change in events)
        {
            try { _bus.Publish(change); }
            catch (Exception error) { errors.Add(error); }
        }
        return errors;
    }

    public void Dispose()
    {
        lock (_lock) { _disposed = true; }
        _subscription.Dispose();
    }
}
