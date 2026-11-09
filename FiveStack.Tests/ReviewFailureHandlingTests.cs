using FiveStack.Controllers;
using FiveStack.Devices;
using FiveStack.Messaging;
using FiveStack.Simulation;
using Microsoft.VisualStudio.TestTools.UnitTesting;

namespace FiveStack.Tests;

[TestClass]
public class ReviewFailureHandlingTests
{
    [TestMethod]
    public void GeneratorPublishesTelemetryWhenResultSubscriberThrows()
    {
        using var bus = new MessageBus();
        using var input = new ValidInput();
        using var generator = new BackupGenerator(input, bus);

        generator.Poll();

        var readings = new List<TelemetryRecord>();
        var results = new List<CommandResult>();

        using var throwingSubscription =
            bus.Subscribe<CommandResult>(
                _ => throw new InvalidOperationException("Result handler failed."));

        using var resultSubscription =
            bus.Subscribe<CommandResult>(results.Add);

        using var telemetrySubscription =
            bus.Subscribe<TelemetryRecord>(readings.Add);

        var command = MakeCommand(BackupGenerator.Id, "Start");

        var error = CaptureAggregate(() => bus.Publish(command));

        Assert.IsTrue(error.Flatten().InnerExceptions.Any(
            exception => exception.Message == "Result handler failed."));

        Assert.HasCount(1, results);
        Assert.IsTrue(results[0].Accepted);
        Assert.AreEqual(command.CommandId, results[0].CommandId);

        Assert.HasCount(1, readings);
        Assert.AreEqual(BackupGenerator.Id, readings[0].DeviceId);
        Assert.AreEqual("Running", readings[0].ControlState);
        Assert.AreEqual(75.0, readings[0].Value);
        Assert.AreEqual("Running", generator.ControlState);
    }

    [TestMethod]
    public void LightingPublishesTelemetryWhenResultSubscriberThrows()
    {
        using var bus = new MessageBus();
        using var input = new ValidInput();
        using var lighting = new EmergencyLighting(input, bus);

        lighting.Poll();

        var readings = new List<TelemetryRecord>();
        var results = new List<CommandResult>();

        using var throwingSubscription =
            bus.Subscribe<CommandResult>(
                _ => throw new InvalidOperationException("Result handler failed."));

        using var resultSubscription =
            bus.Subscribe<CommandResult>(results.Add);

        using var telemetrySubscription =
            bus.Subscribe<TelemetryRecord>(readings.Add);

        var command = MakeCommand(EmergencyLighting.Id, "On");

        var error = CaptureAggregate(() => bus.Publish(command));

        Assert.IsTrue(error.Flatten().InnerExceptions.Any(
            exception => exception.Message == "Result handler failed."));

        Assert.HasCount(1, results);
        Assert.IsTrue(results[0].Accepted);
        Assert.AreEqual(command.CommandId, results[0].CommandId);

        Assert.HasCount(1, readings);
        Assert.AreEqual(EmergencyLighting.Id, readings[0].DeviceId);
        Assert.AreEqual("On", readings[0].ControlState);
        Assert.AreEqual(75.0, readings[0].Value);
        Assert.AreEqual("On", lighting.ControlState);
    }

    [TestMethod]
    public void PollOnceContinuesAfterOneDeviceFails()
    {
        using var bus = new MessageBus();
        using var input = new ValidInput();
        using var generator = new BackupGenerator(input, bus);
        using var lighting = new EmergencyLighting(input, bus);

        var failingDevice = new FailingDevice();

        using var controller = new SCADAController(
            bus,
            new IMonitoredDevice[]
            {
                failingDevice,
                generator,
                lighting
            });

        var updates = new List<TelemetryRecord>();
        controller.TelemetryReceived += updates.Add;

        var error = CaptureAggregate(controller.PollOnce);

        Assert.AreEqual(1, failingDevice.PollCount);
        Assert.HasCount(2, updates);

        Assert.IsNotNull(
            controller.GetLatestTelemetry(BackupGenerator.Id));

        Assert.IsNotNull(
            controller.GetLatestTelemetry(EmergencyLighting.Id));

        Assert.IsTrue(error.ToString().Contains(
            "Simulated device failure.",
            StringComparison.Ordinal));
    }

    [TestMethod]
    public void SendCommandReportsSubscriberFailureAfterDeliveringCommand()
    {
        using var bus = new MessageBus();
        using var input = new ValidInput();

        // Register the failing handler first to verify that later
        // subscribers still receive the command.
        using var throwingSubscription =
            bus.Subscribe<ControlCommand>(
                _ => throw new InvalidOperationException("Command handler failed."));

        using var generator = new BackupGenerator(input, bus);
        using var lighting = new EmergencyLighting(input, bus);

        using var controller = new SCADAController(
            bus,
            new IMonitoredDevice[] { generator, lighting });

        var commands = new List<ControlCommand>();
        var results = new List<CommandResult>();

        using var commandSubscription =
            bus.Subscribe<ControlCommand>(commands.Add);

        controller.CommandCompleted += results.Add;

        controller.PollOnce();

        var error = CaptureAggregate(() =>
        {
            controller.SendCommand(BackupGenerator.Id, "Start");
        });

        Assert.IsTrue(error.Flatten().InnerExceptions.Any(
            exception => exception.Message == "Command handler failed."));

        Assert.HasCount(1, commands);
        Assert.HasCount(1, results);

        Assert.IsTrue(results[0].Accepted);
        Assert.AreEqual(commands[0].CommandId, results[0].CommandId);
        Assert.AreEqual(BackupGenerator.Id, results[0].DeviceId);

        Assert.AreEqual("Running", generator.ControlState);
        Assert.AreEqual("Off", lighting.ControlState);

        var reading =
            controller.GetLatestTelemetry(BackupGenerator.Id);

        Assert.IsNotNull(reading);
        Assert.AreEqual("Running", reading.ControlState);
    }

    private static AggregateException CaptureAggregate(Action action)
    {
        try
        {
            action();
        }
        catch (AggregateException error)
        {
            return error;
        }

        throw new AssertFailedException(
            "Expected an AggregateException, but none was thrown.");
    }

    private static ControlCommand MakeCommand(
        string deviceId,
        string action) => new()
    {
        Source = "Test",
        DeviceId = deviceId,
        CommandId = Guid.NewGuid(),
        Action = action
    };

    private sealed class ValidInput : IInputSource
    {
        public InputSample ReadNext(string deviceId) => new(
            deviceId,
            75.0,
            "%",
            OperatingStatus.Online,
            DateTime.UtcNow);

        public void Reset() { }

        public void Dispose() { }
    }

    private sealed class FailingDevice : IMonitoredDevice
    {
        public string DeviceId => "FailingDevice";

        public LocalAlarmState LocalAlarmState =>
            FiveStack.Messaging.LocalAlarmState.Unknown;

        public double? LastValidValue => null;

        public DateTime? LastValidTimestampUtc => null;

        public int PollCount { get; private set; }

        public void Poll()
        {
            PollCount++;
            throw new InvalidOperationException(
                "Simulated device failure.");
        }
    }
}