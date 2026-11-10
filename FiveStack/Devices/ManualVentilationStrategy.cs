namespace FiveStack.Devices;

// Keeps whatever speed the operator last set.
public sealed class ManualVentilationStrategy : IVentilationStrategy
{
    public string Mode => "Manual";
    public bool NeedsAirQuality => false;

    public int SelectSpeed(int currentSpeed, double? airQualityPpm) => currentSpeed;
}
