using FiveStack.Controllers;
using FiveStack.Devices;
using FiveStack.Messaging;
using FiveStack.Simulation;

namespace FiveStack.Tests;

[TestClass]
public sealed class LeslieCsvIntegrationTests
{
    [TestMethod]
    public void CsvFaultRecoveryLoopingAndCommandsStayIsolated()
    {
        string directory = Path.Combine(Path.GetTempPath(), "FiveStack-Leslie-" + Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(directory);
        try
        {
            File.WriteAllLines(Path.Combine(directory, "AirQualitySensor.csv"),
                ["DeviceId,Value,Unit,Status", "AirQualitySensor,1000,ppm,Online",
                 "AirQualitySensor,not-a-number,ppm,Online", "AirQualitySensor,1001,ppm,Online"]);
            File.WriteAllLines(Path.Combine(directory, "FireSuppression.csv"),
                ["DeviceId,Value,Unit,Status", "FireSuppression,20,%,Online",
                 "FireSuppression,19,%,Online", "FireSuppression,90,%,Online"]);
            using var input = new SimulationDataReader(directory);
            using var bus = new MessageBus();
            var air = new AirQualitySensor(input, bus);
            using var fire = new FireSuppression(input, bus);
            using var controller = new SCADAController(bus, [air, fire]);
            var results = new List<CommandResult>();
            controller.CommandCompleted += results.Add;
            controller.PollOnce();
            Assert.AreEqual(LocalAlarmState.Normal, air.LocalAlarmState);
            Assert.AreEqual(LocalAlarmState.Normal, fire.LocalAlarmState);
            controller.SendCommand(FireSuppression.Id, "Arm");
            controller.PollOnce();
            Assert.AreEqual(LocalAlarmState.Unknown, air.LocalAlarmState);
            Assert.AreEqual(1000.0, air.LastValidValue);
            Assert.AreEqual(LocalAlarmState.Alarm, fire.LocalAlarmState);
            Assert.AreEqual("Armed", fire.ControlState);
            new FireSuppressionActions(controller).RequestActivation(() => true);
            Assert.AreEqual("Activated", fire.ControlState);
            Assert.IsTrue(results.Last().Accepted);
            controller.SendCommand(AirQualitySensor.Id, "Arm");
            Assert.IsFalse(results.Last().Accepted);
            Assert.AreEqual("Activated", fire.ControlState);
            controller.PollOnce();
            Assert.AreEqual(LocalAlarmState.Alarm, air.LocalAlarmState);
            Assert.AreEqual(1001.0, air.LastValidValue);
            controller.PollOnce();
            Assert.AreEqual(1000.0, air.LastValidValue);
            Assert.AreEqual(LocalAlarmState.Normal, air.LocalAlarmState);
            Assert.AreEqual(20.0, fire.LastValidValue);
            Assert.AreEqual("Activated", fire.ControlState);
        }
        finally
        {
            Directory.Delete(directory, true);
        }
    }

    [TestMethod]
    public void AirQualityTelemetryDrivesExistingAutomaticVentilationStrategy()
    {
        string directory = Path.Combine(Path.GetTempPath(), "FiveStack-Air-" + Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(directory);
        try
        {
            File.WriteAllLines(Path.Combine(directory, "AirQualitySensor.csv"),
                ["DeviceId,Value,Unit,Status", "AirQualitySensor,1000,ppm,Online", "AirQualitySensor,1001,ppm,Online"]);
            File.WriteAllLines(Path.Combine(directory, "VentilationUnit.csv"),
                ["DeviceId,Value,Unit,Status", "VentilationUnit,90,%,Online"]);
            using var input = new SimulationDataReader(directory);
            using var bus = new MessageBus();
            var air = new AirQualitySensor(input, bus);
            using var fan = new VentilationUnit(input, bus);
            using var controller = new SCADAController(bus, [air, fan]);
            controller.PollOnce();
            controller.SendCommand(VentilationUnit.Id, "SetMode", "Automatic");
            StringAssert.Contains(fan.ControlState, "30%");
            controller.PollOnce();
            StringAssert.Contains(fan.ControlState, "80%");
        }
        finally
        {
            Directory.Delete(directory, true);
        }
    }
}
