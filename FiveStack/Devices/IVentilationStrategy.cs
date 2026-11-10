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
