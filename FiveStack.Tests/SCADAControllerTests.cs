using FiveStack.Controllers;
using FiveStack.Devices;
using FiveStack.Messaging;
using FiveStack.Simulation;
using Microsoft.VisualStudio.TestTools.UnitTesting;

namespace FiveStack.Tests;

[TestClass]
public class SCADAControllerTests
{
    [TestMethod]
    public void PollOnceCollectsTelemetryFromBothDevices()
    {
        using var bus = new MessageBus();
        using var input = new FakeInput();
        using var generator = new BackupGenerator(input, bus);
        using var lighting = new EmergencyLighting(input, bus);
        using var controller = new SCADAController(
            bus, new IMonitoredDevice[] { generator, lighting });

        var updates = new List<TelemetryRecord>();
        controller.TelemetryReceived += updates.Add;

        controller.PollOnce();

        Assert.HasCount(2, updates);

        var generatorReading =
            controller.GetLatestTelemetry(BackupGenerator.Id);
        var lightingReading =
            controller.GetLatestTelemetry(EmergencyLighting.Id);

        Assert.IsNotNull(generatorReading);
        Assert.IsNotNull(lightingReading);
        Assert.AreEqual(75.0, generatorReading.Value);
        Assert.AreEqual("Stopped", generatorReading.ControlState);
        Assert.AreEqual(90.0, lightingReading.Value);
        Assert.AreEqual("Off", lightingReading.ControlState);
    }

    [TestMethod]
    public void GeneratorCommandDoesNotChangeLighting()
    {
        using var bus = new MessageBus();
        using var input = new FakeInput();
        using var generator = new BackupGenerator(input, bus);
        using var lighting = new EmergencyLighting(input, bus);
        using var controller = new SCADAController(
            bus, new IMonitoredDevice[] { generator, lighting });

        var results = new List<CommandResult>();
        controller.CommandCompleted += results.Add;

        controller.PollOnce();
        var commandId =
            controller.SendCommand(BackupGenerator.Id, "Start");

        Assert.HasCount(1, results);
        Assert.IsTrue(results[0].Accepted);
        Assert.AreEqual(commandId, results[0].CommandId);
        Assert.AreEqual(BackupGenerator.Id, results[0].DeviceId);
        Assert.AreEqual("Running", generator.ControlState);
        Assert.AreEqual("Off", lighting.ControlState);

        var reading =
            controller.GetLatestTelemetry(BackupGenerator.Id);

        Assert.IsNotNull(reading);
        Assert.AreEqual("Running", reading.ControlState);
    }

    [TestMethod]
    public void LightingCommandDoesNotChangeGenerator()
    {
        using var bus = new MessageBus();
        using var input = new FakeInput();
        using var generator = new BackupGenerator(input, bus);
        using var lighting = new EmergencyLighting(input, bus);
        using var controller = new SCADAController(
            bus, new IMonitoredDevice[] { generator, lighting });

        var results = new List<CommandResult>();
        controller.CommandCompleted += results.Add;

        controller.PollOnce();
        var commandId =
            controller.SendCommand(EmergencyLighting.Id, "On");

        Assert.HasCount(1, results);
        Assert.IsTrue(results[0].Accepted);
        Assert.AreEqual(commandId, results[0].CommandId);
        Assert.AreEqual("On", lighting.ControlState);
        Assert.AreEqual("Stopped", generator.ControlState);
    }

    [TestMethod]
    public void UnknownTargetProducesCorrelatedRejection()
    {
        using var bus = new MessageBus();
        using var input = new FakeInput();
        using var generator = new BackupGenerator(input, bus);
        using var controller = new SCADAController(
            bus, new IMonitoredDevice[] { generator });

        var results = new List<CommandResult>();
        var commands = new List<ControlCommand>();

        controller.CommandCompleted += results.Add;
        using var subscription =
            bus.Subscribe<ControlCommand>(commands.Add);

        controller.PollOnce();
        var commandId =
            controller.SendCommand("UnknownDevice", "Start");

        Assert.HasCount(1, commands);
        Assert.HasCount(1, results);
        Assert.IsFalse(results[0].Accepted);
        Assert.AreEqual(commandId, results[0].CommandId);
        Assert.IsFalse(string.IsNullOrWhiteSpace(results[0].Reason));
        Assert.AreEqual("Stopped", generator.ControlState);
    }

    [TestMethod]
    public void ReadOnlyTargetProducesRejection()
    {
        using var bus = new MessageBus();
        var sensor = new ReadOnlyDevice();
        using var controller = new SCADAController(
            bus, new IMonitoredDevice[] { sensor });

        var results = new List<CommandResult>();
        controller.CommandCompleted += results.Add;

        var commandId =
            controller.SendCommand(sensor.DeviceId, "Start");

        Assert.HasCount(1, results);
        Assert.IsFalse(results[0].Accepted);
        Assert.AreEqual(commandId, results[0].CommandId);
        Assert.IsFalse(string.IsNullOrWhiteSpace(results[0].Reason));
    }

    [TestMethod]
    public void OfflineGeneratorRejectsControllerCommand()
    {
        using var bus = new MessageBus();
        using var input = new FakeInput();
        using var generator = new BackupGenerator(input, bus);
        using var controller = new SCADAController(
            bus, new IMonitoredDevice[] { generator });

        var results = new List<CommandResult>();
        controller.CommandCompleted += results.Add;

        controller.PollOnce();
        controller.SendCommand(BackupGenerator.Id, "Start");

        input.GeneratorStatus = OperatingStatus.Offline;
        controller.PollOnce();

        var commandId =
            controller.SendCommand(BackupGenerator.Id, "Stop");

        Assert.HasCount(2, results);
        Assert.IsFalse(results.Last().Accepted);
        Assert.AreEqual(commandId, results.Last().CommandId);
        Assert.AreEqual("Running", generator.ControlState);

        var reading =
            controller.GetLatestTelemetry(BackupGenerator.Id);

        Assert.IsNotNull(reading);
        Assert.AreEqual(
            OperatingStatus.Offline, reading.OperatingStatus);
        Assert.IsNull(reading.Value);
        Assert.AreEqual(75.0, generator.LastValidValue);
    }

    [TestMethod]
    public void UnsupportedActionIsRejectedThroughController()
    {
        using var bus = new MessageBus();
        using var input = new FakeInput();
        using var generator = new BackupGenerator(input, bus);
        using var controller = new SCADAController(
            bus, new IMonitoredDevice[] { generator });

        var results = new List<CommandResult>();
        controller.CommandCompleted += results.Add;

        controller.PollOnce();
        var commandId =
            controller.SendCommand(BackupGenerator.Id, "Activate");

        Assert.HasCount(1, results);
        Assert.IsFalse(results[0].Accepted);
        Assert.AreEqual(commandId, results[0].CommandId);
        Assert.AreEqual("Stopped", generator.ControlState);
    }

    [TestMethod]
    public void DuplicateDeviceIdsAreRejected()
    {
        using var bus = new MessageBus();
        var sensor = new ReadOnlyDevice();
        bool rejected = false;

        try
        {
            using var controller = new SCADAController(
                bus, new IMonitoredDevice[] { sensor, sensor });
        }
        catch (ArgumentException)
        {
            rejected = true;
        }

        Assert.IsTrue(rejected);
    }

    [TestMethod]
    public void DisposeReleasesControllerSubscriptions()
    {
        using var bus = new MessageBus();
        using var input = new FakeInput();
        using var generator = new BackupGenerator(input, bus);
        using var controller = new SCADAController(
            bus, new IMonitoredDevice[] { generator });

        int updateCount = 0;
        int resultCount = 0;

        controller.TelemetryReceived += _ => updateCount++;
        controller.CommandCompleted += _ => resultCount++;

        controller.PollOnce();
        Assert.AreEqual(1, updateCount);

        controller.Dispose();

        generator.Poll();

        bus.Publish(new ControlCommand
        {
            Source = "Test",
            DeviceId = BackupGenerator.Id,
            CommandId = Guid.NewGuid(),
            Action = "Start"
        });

        Assert.AreEqual(1, updateCount);
        Assert.AreEqual(0, resultCount);

        // Disposing the controller does not dispose its devices.
        Assert.AreEqual("Running", generator.ControlState);
    }

    private sealed class FakeInput : IInputSource
    {
        public OperatingStatus GeneratorStatus { get; set; }
            = OperatingStatus.Online;

        public InputSample ReadNext(string deviceId)
        {
            var status = deviceId == BackupGenerator.Id
                ? GeneratorStatus
                : OperatingStatus.Online;

            double? value = status == OperatingStatus.Online
                ? (deviceId == BackupGenerator.Id ? 75.0 : 90.0)
                : null;

            return new InputSample(
                deviceId,
                value,
                "%",
                status,
                DateTime.UtcNow);
        }

        public void Reset() { }

        public void Dispose() { }
    }

    private sealed class ReadOnlyDevice : IMonitoredDevice
    {
        public string DeviceId => "TestSensor";

        public LocalAlarmState LocalAlarmState =>
            FiveStack.Messaging.LocalAlarmState.Normal;

        public double? LastValidValue => 25.0;

        public DateTime? LastValidTimestampUtc => null;

        public void Poll() { }
    }
}