namespace FiveStack;

public class SensorReading
{
    public static bool IsTemperatureCritical(double temperature)
    {
        return temperature > 40.0;
    }
}
