using FiveStack.Controllers;
using FiveStack.Devices;
using FiveStack.Messaging;
using FiveStack.Simulation;
using Microsoft.VisualStudio.TestTools.UnitTesting;

namespace FiveStack.Tests;

[TestClass]
public class DeviceCsvIntegrationTests
{
    [TestMethod]
    public void CsvReadingsLoopWithoutChangingControlSettings()
    {
        using var files = new CsvFiles();

        files.Write(
            BackupGenerator.Id,
            "BackupGenerator,100,%,Online",
            "BackupGenerator,19,%,Online");

        files.Write(
            EmergencyLighting.Id,
            "EmergencyLighting,90,%,Online",
            "EmergencyLighting,15,%,Online");

        using var bus = new MessageBus();
        using var input = new SimulationDataReader(files.DirectoryPath);
        using var generator = new BackupGenerator(input, bus);
        using var lighting = new EmergencyLighting(input, bus);
        using var controller = new SCADAController(
            bus, new IMonitoredDevice[] { generator, lighting });

        controller.PollOnce();

        Assert.AreEqual(100.0, generator.LastValidValue);
        Assert.AreEqual(90.0, lighting.LastValidValue);

        controller.SendCommand(BackupGenerator.Id, "Start");
        controller.SendCommand(EmergencyLighting.Id, "On");

        controller.PollOnce();

        Assert.AreEqual(19.0, generator.LastValidValue);
        Assert.AreEqual(15.0, lighting.LastValidValue);
        Assert.AreEqual(LocalAlarmState.Alarm, generator.LocalAlarmState);
        Assert.AreEqual(LocalAlarmState.Alarm, lighting.LocalAlarmState);
        Assert.AreEqual("Running", generator.ControlState);
        Assert.AreEqual("On", lighting.ControlState);

        // Both files return to their first data row.
        controller.PollOnce();

        Assert.AreEqual(100.0, generator.LastValidValue);
        Assert.AreEqual(90.0, lighting.LastValidValue);
        Assert.AreEqual(LocalAlarmState.Normal, generator.LocalAlarmState);
        Assert.AreEqual(LocalAlarmState.Normal, lighting.LocalAlarmState);
        Assert.AreEqual("Running", generator.ControlState);
        Assert.AreEqual("On", lighting.ControlState);
    }

    [TestMethod]
    public void MissingGeneratorFileDoesNotStopLightingAndCanRecover()
    {
        using var files = new CsvFiles();

        files.Write(
            EmergencyLighting.Id,
            "EmergencyLighting,80,%,Online");

        using var bus = new MessageBus();
        using var input = new SimulationDataReader(files.DirectoryPath);
        using var generator = new BackupGenerator(input, bus);
        using var lighting = new EmergencyLighting(input, bus);
        using var controller = new SCADAController(
            bus, new IMonitoredDevice[] { generator, lighting });

        var results = new List<CommandResult>();
        controller.CommandCompleted += results.Add;

        controller.PollOnce();

        var fault = controller.GetLatestTelemetry(BackupGenerator.Id);

        Assert.IsNotNull(fault);
        Assert.AreEqual(OperatingStatus.Fault, fault.OperatingStatus);
        Assert.AreEqual(80.0, lighting.LastValidValue);

        controller.SendCommand(BackupGenerator.Id, "Start");
        controller.SendCommand(EmergencyLighting.Id, "On");

        Assert.HasCount(2, results);
        Assert.IsFalse(results[0].Accepted);
        Assert.IsTrue(results[1].Accepted);
        Assert.AreEqual("Stopped", generator.ControlState);
        Assert.AreEqual("On", lighting.ControlState);

        files.Write(
            BackupGenerator.Id,
            "BackupGenerator,60,%,Online");

        controller.PollOnce();
        controller.SendCommand(BackupGenerator.Id, "Start");

        Assert.AreEqual(60.0, generator.LastValidValue);
        Assert.IsTrue(results.Last().Accepted);
        Assert.AreEqual("Running", generator.ControlState);
    }

    [TestMethod]
    public void MalformedBatteryRowPreservesLastReadingAndRecovers()
    {
        using var files = new CsvFiles();

        files.Write(
            EmergencyLighting.Id,
            "EmergencyLighting,80,%,Online",
            "EmergencyLighting,invalid,%,Online",
            "EmergencyLighting,70,%,Online");

        using var bus = new MessageBus();
        using var input = new SimulationDataReader(files.DirectoryPath);
        using var lighting = new EmergencyLighting(input, bus);
        using var controller = new SCADAController(
            bus, new IMonitoredDevice[] { lighting });

        var results = new List<CommandResult>();
        controller.CommandCompleted += results.Add;

        controller.PollOnce();
        controller.SendCommand(EmergencyLighting.Id, "On");

        var previousTime = lighting.LastValidTimestampUtc;

        controller.PollOnce();

        var fault = controller.GetLatestTelemetry(EmergencyLighting.Id);

        Assert.IsNotNull(fault);
        Assert.AreEqual(OperatingStatus.Fault, fault.OperatingStatus);
        Assert.IsNull(fault.Value);
        Assert.AreEqual(80.0, lighting.LastValidValue);
        Assert.AreEqual(previousTime, lighting.LastValidTimestampUtc);
        Assert.AreEqual("On", lighting.ControlState);

        controller.SendCommand(EmergencyLighting.Id, "Off");

        Assert.IsFalse(results.Last().Accepted);
        Assert.AreEqual("On", lighting.ControlState);

        controller.PollOnce();
        controller.SendCommand(EmergencyLighting.Id, "Off");

        Assert.AreEqual(70.0, lighting.LastValidValue);
        Assert.IsTrue(results.Last().Accepted);
        Assert.AreEqual("Off", lighting.ControlState);
    }

    private sealed class CsvFiles : IDisposable
    {
        public string DirectoryPath { get; } = Path.Combine(
            Path.GetTempPath(),
            "FiveStack-tests-" + Guid.NewGuid().ToString("N"));

        public CsvFiles()
        {
            Directory.CreateDirectory(DirectoryPath);
        }

        public void Write(string deviceId, params string[] rows)
        {
            var lines = new List<string>
            {
                "DeviceId,Value,Unit,Status"
            };

            lines.AddRange(rows);

            File.WriteAllLines(
                Path.Combine(DirectoryPath, deviceId + ".csv"),
                lines);
        }

        public void Dispose()
        {
            Directory.Delete(DirectoryPath, recursive: true);
        }
    }
}