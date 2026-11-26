using FiveStack.Messaging;
using FiveStack.Simulation;

namespace FiveStack.Devices;

public sealed class TemperatureSensor : IMonitoredDevice
{
    public const string Id = "TemperatureSensor";
    public const string Unit = "C";
    public const double AlarmAbove = 30.0;

    private readonly IInputSource _input;
    private readonly IMessageBus _bus;

    public TemperatureSensor(IInputSource input, IMessageBus bus)
    {
        ArgumentNullException.ThrowIfNull(input);
        ArgumentNullException.ThrowIfNull(bus);
        _input = input;
        _bus = bus;
    }

    public string DeviceId => Id;
    public LocalAlarmState LocalAlarmState { get; private set; } = LocalAlarmState.Unknown;
    public double? LastValidValue { get; private set; }
    public DateTime? LastValidTimestampUtc { get; private set; }

    public void Poll()
    {
        var sample = _input.ReadNext(Id);

        // The reader checks Online values, but never trust an Online sample without a finite value.
        bool valid = sample.OperatingStatus == OperatingStatus.Online
            && sample.Value is double value
            && double.IsFinite(value);

        double? reading = valid ? sample.Value : null;
        var status = sample.OperatingStatus;
        if (!valid && status == OperatingStatus.Online)
        {
            status = OperatingStatus.Fault;
        }

        if (reading is double current)
        {
            LastValidValue = current;
            LastValidTimestampUtc = sample.TimestampUtc;
            LocalAlarmState = current > AlarmAbove ? LocalAlarmState.Alarm : LocalAlarmState.Normal;
        }
        else
        {
            LocalAlarmState = LocalAlarmState.Unknown;
        }

        _bus.Publish(new TelemetryRecord
        {
            Source = Id,
            DeviceId = Id,
            TimestampUtc = sample.TimestampUtc,
            Value = reading,
            Unit = Unit,
            OperatingStatus = status,
            Reason = sample.Error,
            LocalAlarmState = LocalAlarmState
        });
    }
}
