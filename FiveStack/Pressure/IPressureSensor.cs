namespace FiveStack.Pressure
{
    public interface IPressureSensor
    {
        string SensorId { get; }

        PressureReading ReadPressure();

        PressureAlarm GetAlarm();

        PressureHealth GetHealth();

        void UpdatePressure(double value);
    }
}
