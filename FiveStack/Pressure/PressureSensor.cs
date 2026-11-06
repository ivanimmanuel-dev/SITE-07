using System;

namespace FiveStack.Pressure
{
    public class PressureSensor : IPressureSensor
    {
        public string SensorId { get; }

        private double pressure;
        private PressureHealth health;
        private PressureAlarm alarm;

        private readonly double minPressure;
        private readonly double maxPressure;

        public PressureSensor(
            string sensorId,
            double minPressure,
            double maxPressure)
        {
            if (string.IsNullOrWhiteSpace(sensorId))
                throw new ArgumentException("Sensor ID required.");

            if (!double.IsFinite(minPressure) ||
                !double.IsFinite(maxPressure) ||
                minPressure >= maxPressure)
                throw new ArgumentException(
                    "Invalid pressure thresholds.");

            SensorId = sensorId;
            this.minPressure = minPressure;
            this.maxPressure = maxPressure;

            health = PressureHealth.Online;
            alarm = PressureAlarm.InvalidReading;
            pressure = double.NaN;
        }

        public void UpdatePressure(double value)
        {
            if (health != PressureHealth.Online)
            {
                alarm = PressureAlarm.DeviceUnavailable;
                return;
            }

            pressure = value;

            if (!double.IsFinite(value) || value < 0)
            {
                alarm = PressureAlarm.InvalidReading;
            }
            else if (value < minPressure)
            {
                alarm = PressureAlarm.LowPressure;
            }
            else if (value > maxPressure)
            {
                alarm = PressureAlarm.HighPressure;
            }
            else
            {
                alarm = PressureAlarm.Normal;
            }
        }

        public PressureReading ReadPressure()
        {
            double? validPressure =
                health == PressureHealth.Online &&
                double.IsFinite(pressure) &&
                pressure >= 0
                    ? pressure
                    : null;

            return new PressureReading
            {
                Value = validPressure,
                Health = health,
                Alarm = GetAlarm()
            };
        }

        public PressureAlarm GetAlarm()
        {
            return health == PressureHealth.Online
                ? alarm
                : PressureAlarm.DeviceUnavailable;
        }

        public PressureHealth GetHealth()
        {
            return health;
        }

        // Used to simulate hardware availability
        public void SetHealth(PressureHealth newHealth)
        {
            health = newHealth;

            if (newHealth != PressureHealth.Online)
            {
                pressure = double.NaN;
                alarm = PressureAlarm.DeviceUnavailable;
            }
            else
            {
                pressure = double.NaN;
                alarm = PressureAlarm.InvalidReading;
            }
        }
    }
}
