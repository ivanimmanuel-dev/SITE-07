using FiveStack.Controllers;
using FiveStack.Devices;
using FiveStack.Messaging;
using FiveStack.Simulation;

namespace FiveStack.Tests;

[TestClass]
public sealed class AirQualityVentilationTests
{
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
