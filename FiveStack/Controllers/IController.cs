using FiveStack.Messaging;

namespace FiveStack.Controllers;

// The controller interface MainDashboard calls (REQ-INT-006). SCADAController implements it;
// the dashboard depends only on this, never on the concrete controller.
public interface IController
{
    // Raised on the publishing thread; a WPF subscriber must dispatch to its UI thread.
    event Action<TelemetryRecord>? TelemetryReceived;
    event Action<CommandResult>? CommandCompleted;

    // Polls every registered device once.
    void PollOnce();

    // Publishes a command to a device and returns its id; the outcome arrives as a CommandResult.
    Guid SendCommand(string deviceId, string action, object? payload = null);

    // The latest telemetry received from a device, or null before its first reading.
    TelemetryRecord? GetLatestTelemetry(string deviceId);
}
