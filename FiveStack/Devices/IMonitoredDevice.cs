using FiveStack.Messaging;

namespace FiveStack.Devices;

// Proposed shared contract for every device. T03 will confirm it.
public interface IMonitoredDevice
{
    string DeviceId { get; }

    // Local alarm from the current reading. Unknown when the source is unavailable.
    LocalAlarmState LocalAlarmState { get; }

    // Last reading that was valid, kept so the HMI can mark it stale when input is lost.
    double? LastValidValue { get; }
    DateTime? LastValidTimestampUtc { get; }

    // Reads one sample and publishes telemetry. SCADAController calls this each polling cycle.
    void Poll();
}
