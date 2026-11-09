
using FiveStack.Pressure;
using Microsoft.VisualStudio.TestTools.UnitTesting;

namespace FiveStack.Tests
{
    [TestClass]
    public class PressureSensorTests
    {
        private static PressureSensor CreateSensor()
        {
            return new PressureSensor("PRESSURE-001", 95, 115);
        }

        [TestMethod]
        public void T01_NormalReading()
        {
            var sensor = CreateSensor();
            sensor.UpdatePressure(105);

            Assert.AreEqual(
                PressureAlarm.Normal, sensor.GetAlarm());
        }

        [TestMethod]
        public void T02_LowPressureAlarm()
        {
            var sensor = CreateSensor();
            sensor.UpdatePressure(94);

            Assert.AreEqual(
                PressureAlarm.LowPressure, sensor.GetAlarm());
        }

        [TestMethod]
        public void T03_HighPressureAlarm()
        {
            var sensor = CreateSensor();
            sensor.UpdatePressure(116);

            Assert.AreEqual(
                PressureAlarm.HighPressure, sensor.GetAlarm());
        }

        [TestMethod]
        public void T04_AlarmClears()
        {
            var sensor = CreateSensor();

            sensor.UpdatePressure(116);
            Assert.AreEqual(
                PressureAlarm.HighPressure, sensor.GetAlarm());

            sensor.UpdatePressure(105);
            Assert.AreEqual(
                PressureAlarm.Normal, sensor.GetAlarm());
        }

        [TestMethod]
        public void T05_LowerBoundary()
        {
            var sensor = CreateSensor();
            sensor.UpdatePressure(95);

            Assert.AreEqual(
                PressureAlarm.Normal, sensor.GetAlarm());
        }

        [TestMethod]
        public void T06_UpperBoundary()
        {
            var sensor = CreateSensor();
            sensor.UpdatePressure(115);

            Assert.AreEqual(
                PressureAlarm.Normal, sensor.GetAlarm());
        }

        [TestMethod]
        public void T07_NegativeInputRejected()
        {
            var sensor = CreateSensor();
            sensor.UpdatePressure(-10);

            Assert.AreEqual(
                PressureAlarm.InvalidReading, sensor.GetAlarm());
        }

        [TestMethod]
        public void T08_NaNInputRejected()
        {
            var sensor = CreateSensor();
            sensor.UpdatePressure(double.NaN);

            Assert.AreEqual(
                PressureAlarm.InvalidReading, sensor.GetAlarm());
        }

        [TestMethod]
        public void T09_OfflineDevice()
        {
            var sensor = CreateSensor();

            sensor.SetHealth(PressureHealth.Offline);
            sensor.UpdatePressure(105);

            Assert.AreEqual(
                PressureAlarm.DeviceUnavailable,
                sensor.GetAlarm());
        }

        [TestMethod]
        public void T10_DeviceRecovery()
        {
            var sensor = CreateSensor();

            sensor.SetHealth(PressureHealth.Offline);
            sensor.SetHealth(PressureHealth.Online);
            sensor.UpdatePressure(105);

            Assert.AreEqual(
                PressureAlarm.Normal, sensor.GetAlarm());
        }

        [TestMethod]
        public void T11_PressureReadingValue()
        {
            var sensor = CreateSensor();
            sensor.UpdatePressure(105);

            var reading = sensor.ReadPressure();

            Assert.AreEqual(105.0, reading.Value);
        }

        [TestMethod]
        public void T12_PressureUnit()
        {
            var sensor = CreateSensor();
            sensor.UpdatePressure(105);

            var reading = sensor.ReadPressure();

            Assert.AreEqual("kPa", reading.Unit);
        }
    }
}
