namespace FiveStack.Devices;

// Shared contract for the six controllable devices.
// Commands reach a device as ControlCommand messages on the bus, and it answers with a
// CommandResult, so the interface only adds the current setting. Disposing releases
// the device's bus subscriptions.
public interface IControllableDevice : IMonitoredDevice, IDisposable
{
    // The current setting, for example "Manual 45%".
    string ControlState { get; }
}
