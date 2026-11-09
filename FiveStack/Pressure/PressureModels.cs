namespace FiveStack.Pressure
{
    public enum PressureHealth
    {
        Online,
        Offline,
        Error
    }

    public enum PressureAlarm
    {
        Normal,
        LowPressure,
        HighPressure,
        InvalidReading,
        DeviceUnavailable
    }

    public class PressureReading
    {
        public double? Value { get; set; }
        public string Unit { get; set; } = "kPa";
        public PressureHealth Health { get; set; }
        public PressureAlarm Alarm { get; set; }
    }
}
