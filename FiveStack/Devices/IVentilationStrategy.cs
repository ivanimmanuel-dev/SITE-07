namespace FiveStack.Devices;

// Chooses the ventilation speed for one operating mode (Strategy pattern).
public interface IVentilationStrategy
{
    string Mode { get; }

    // True when the mode follows air quality and cannot work without a valid reading.
    bool NeedsAirQuality { get; }

    // The speed to use. airQualityPpm is null when no valid reading is available.
    int SelectSpeed(int currentSpeed, double? airQualityPpm);
}

// Keeps whatever speed the operator last set.
public sealed class ManualVentilationStrategy : IVentilationStrategy
{
    public string Mode => "Manual";
    public bool NeedsAirQuality => false;

    public int SelectSpeed(int currentSpeed, double? airQualityPpm) => currentSpeed;
}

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
