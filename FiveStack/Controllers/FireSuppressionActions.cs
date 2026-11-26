namespace FiveStack.Controllers;

/// <summary>Application boundary for an HMI confirmation dialog; cancellation sends no command.</summary>
public sealed class FireSuppressionActions(IController controller)
{
    public Guid Arm() => controller.SendCommand(Devices.FireSuppression.Id, "Arm");

    // The HMI supplies a dialog callback. Invoke it on the UI thread before publishing.
    public Guid? RequestActivation(Func<bool> confirmActivation)
    {
        ArgumentNullException.ThrowIfNull(confirmActivation);
        return confirmActivation()
            ? controller.SendCommand(Devices.FireSuppression.Id, "Activate")
            : null;
    }
}
