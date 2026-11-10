namespace FiveStack.Devices;

// 30 percent at 1000 ppm or below, 80 percent above. Holds the speed without a valid reading.
public sealed class AutomaticVentilationStrategy : IVentilationStrategy
{
    public const double ThresholdPpm = 1000;
    public const int LowSpeed = 30;
    public const int HighSpeed = 80;

    public string Mode => "Automatic";
    public bool NeedsAirQuality => true;

    public int SelectSpeed(int currentSpeed, double? airQualityPpm) =>
        airQualityPpm is double ppm ? (ppm > ThresholdPpm ? HighSpeed : LowSpeed) : currentSpeed;
}
