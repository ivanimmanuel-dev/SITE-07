
using FiveStack.Pressure;
using System;

namespace FiveStack
{
    public static class PressureSensorTests
    {
        public static void Run()
        {
            int passed = 0;
            int failed = 0;

            void Test(string name, bool condition)
            {
                if (condition)
                {
                    Console.WriteLine($"PASS: {name}");
                    passed++;
                }
                else
                {
                    Console.WriteLine($"FAIL: {name}");
                    failed++;
                }
            }

            // Example thresholds for simulation only
            var sensor = new PressureSensor(
                "PRESSURE-001", 20, 80);

            // T01: Normal pressure
            sensor.UpdatePressure(50);
            Test("T01 - Normal reading",
                sensor.GetAlarm() == PressureAlarm.Normal);

            // T02: Low pressure
            sensor.UpdatePressure(10);
            Test("T02 - Low pressure alarm",
                sensor.GetAlarm() == PressureAlarm.LowPressure);

            // T03: High pressure
            sensor.UpdatePressure(90);
            Test("T03 - High pressure alarm",
                sensor.GetAlarm() == PressureAlarm.HighPressure);

            // T04: Alarm returns to normal
            sensor.UpdatePressure(50);
            Test("T04 - Alarm clears",
                sensor.GetAlarm() == PressureAlarm.Normal);

            // T05: Negative reading
            sensor.UpdatePressure(-10);
            Test("T05 - Negative input rejected",
                sensor.GetAlarm() ==
                    PressureAlarm.InvalidReading);

            // T06: Invalid numeric input
            sensor.UpdatePressure(double.NaN);
            Test("T06 - NaN rejected",
                sensor.GetAlarm() ==
                    PressureAlarm.InvalidReading);

            // T07: Offline device
            sensor.SetHealth(PressureHealth.Offline);
            sensor.UpdatePressure(50);
            Test("T07 - Offline device",
                sensor.GetAlarm() ==
                    PressureAlarm.DeviceUnavailable);

            // T08: Device recovery
            sensor.SetHealth(PressureHealth.Online);
            sensor.UpdatePressure(50);
            Test("T08 - Device recovery",
                sensor.GetAlarm() == PressureAlarm.Normal);

            Console.WriteLine();
            Console.WriteLine($"Passed: {passed}");
            Console.WriteLine($"Failed: {failed}");
        }
    }
}
