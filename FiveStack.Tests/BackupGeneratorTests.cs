using FiveStack.Devices;
using FiveStack.Messaging;
using FiveStack.Simulation;
using Microsoft.VisualStudio.TestTools.UnitTesting;

namespace FiveStack.Tests;

[TestClass]
public class BackupGeneratorTests
{
    [TestMethod]
    public void StartsStopped()
    {
        using var bus = new MessageBus();
        using var input = new FakeInput();
        using var generator = new BackupGenerator(input, bus);

        Assert.AreEqual("Stopped", generator.ControlState);
        Assert.IsNull(generator.LastValidValue);
    }

    [TestMethod]
    public void StartAndStopPublishCorrelatedResultsAndTelemetry()
    {
        using var bus = new MessageBus();
        using var input = new FakeInput();
        using var generator = new BackupGenerator(input, bus);

        var results = new List<CommandResult>();
        var readings = new List<TelemetryRecord>();
        using var resultSubscription =
            bus.Subscribe<CommandResult>(results.Add);
        using var telemetrySubscription =
            bus.Subscribe<TelemetryRecord>(readings.Add);

        generator.Poll();

        foreach (var action in new[] { "Start", "Stop" })
        {
            var command = Command(action);
            bus.Publish(command);

            var expected = action == "Start" ? "Running" : "Stopped";
            var result = results.Last();

            Assert.IsTrue(result.Accepted);
            Assert.AreEqual(command.CommandId, result.CommandId);
            Assert.AreEqual(BackupGenerator.Id, result.DeviceId);
            Assert.AreEqual(action, result.Action);
            Assert.AreEqual(expected, result.ControlState);
            Assert.AreEqual(expected, readings.Last().ControlState);
            Assert.AreEqual(75.0, readings.Last().Value);
        }

        Assert.AreEqual(2, results.Count);
        Assert.AreEqual(3, readings.Count);
    }

    [TestMethod]
    public void RepeatedStartIsAccepted()
    {
        using var bus = new MessageBus();
        using var input = new FakeInput();
        using var generator = new BackupGenerator(input, bus);

        var results = new List<CommandResult>();
        using var subscription = bus.Subscribe<CommandResult>(results.Add);

        generator.Poll();
        bus.Publish(Command("Start"));
        bus.Publish(Command("Start"));

        Assert.AreEqual(2, results.Count);
        Assert.IsTrue(results.All(result => result.Accepted));
        Assert.AreEqual("Running", generator.ControlState);
    }

    [TestMethod]
    [DataRow(OperatingStatus.Offline)]
    [DataRow(OperatingStatus.Fault)]
    public void UnavailableInputRejectsCommandsAndPreservesState(
        OperatingStatus status)
    {
        using var bus = new MessageBus();
        using var input = new FakeInput();
        using var generator = new BackupGenerator(input, bus);

        CommandResult? result = null;
        using var subscription =
            bus.Subscribe<CommandResult>(message => result = message);

        generator.Poll();
        bus.Publish(Command("Start"));

        var previousValue = generator.LastValidValue;
        var previousTime = generator.LastValidTimestampUtc;

        input.Sample = input.Sample with
        {
            OperatingStatus = status,
            Value = null
        };

        generator.Poll();
        bus.Publish(Command("Stop"));

        Assert.IsNotNull(result);
        Assert.IsFalse(result.Accepted);
        Assert.IsFalse(string.IsNullOrWhiteSpace(result.Reason));
        Assert.AreEqual("Running", generator.ControlState);
        Assert.AreEqual(previousValue, generator.LastValidValue);
        Assert.AreEqual(previousTime, generator.LastValidTimestampUtc);
        Assert.AreEqual(LocalAlarmState.Unknown, generator.LocalAlarmState);
    }

    [TestMethod]
    [DataRow(19.0, LocalAlarmState.Alarm)]
    [DataRow(20.0, LocalAlarmState.Normal)]
    [DataRow(100.0, LocalAlarmState.Normal)]
    public void FuelAlarmUsesTwentyPercentBoundary(
        double fuel, LocalAlarmState expected)
    {
        using var bus = new MessageBus();
        using var input = new FakeInput();
        input.Sample = input.Sample with { Value = fuel };
        using var generator = new BackupGenerator(input, bus);

        generator.Poll();

        Assert.AreEqual(expected, generator.LocalAlarmState);
        Assert.AreEqual(fuel, generator.LastValidValue);
    }

    [TestMethod]
    [DataRow(-1.0)]
    [DataRow(101.0)]
    [DataRow(double.NaN)]
    [DataRow(double.PositiveInfinity)]
    public void InvalidFuelProducesFault(double fuel)
    {
        using var bus = new MessageBus();
        using var input = new FakeInput();
        input.Sample = input.Sample with { Value = fuel };
        using var generator = new BackupGenerator(input, bus);

        TelemetryRecord? reading = null;
        using var subscription =
            bus.Subscribe<TelemetryRecord>(message => reading = message);

        generator.Poll();

        Assert.IsNotNull(reading);
        Assert.AreEqual(OperatingStatus.Fault, reading.OperatingStatus);
        Assert.IsNull(reading.Value);
        Assert.IsNull(generator.LastValidValue);
        Assert.AreEqual(LocalAlarmState.Unknown, generator.LocalAlarmState);
    }

    [TestMethod]
    [DataRow("Activate", false)]
    [DataRow("Start", true)]
    public void UnsupportedActionOrPayloadIsRejected(
        string action, bool hasPayload)
    {
        using var bus = new MessageBus();
        using var input = new FakeInput();
        using var generator = new BackupGenerator(input, bus);

        CommandResult? result = null;
        using var subscription =
            bus.Subscribe<CommandResult>(message => result = message);

        generator.Poll();
        bus.Publish(Command(action) with
        {
            Payload = hasPayload ? 50 : null
        });

        Assert.IsNotNull(result);
        Assert.IsFalse(result.Accepted);
        Assert.IsFalse(string.IsNullOrWhiteSpace(result.Reason));
        Assert.AreEqual("Stopped", generator.ControlState);
    }

    [TestMethod]
    public void CommandBeforeFirstPollIsRejected()
    {
        using var bus = new MessageBus();
        using var input = new FakeInput();
        using var generator = new BackupGenerator(input, bus);

        CommandResult? result = null;
        using var subscription =
            bus.Subscribe<CommandResult>(message => result = message);

        bus.Publish(Command("Start"));

        Assert.IsNotNull(result);
        Assert.IsFalse(result.Accepted);
        Assert.AreEqual("Stopped", generator.ControlState);
    }

    [TestMethod]
    public void CommandsForOtherDevicesAreIgnored()
    {
        using var bus = new MessageBus();
        using var input = new FakeInput();
        using var generator = new BackupGenerator(input, bus);

        int resultCount = 0;
        using var subscription =
            bus.Subscribe<CommandResult>(_ => resultCount++);

        generator.Poll();
        bus.Publish(Command("Start") with
        {
            DeviceId = "EmergencyLighting"
        });

        Assert.AreEqual(0, resultCount);
        Assert.AreEqual("Stopped", generator.ControlState);
    }

    [TestMethod]
    public void FuelPollingDoesNotOverwriteRunningState()
    {
        using var bus = new MessageBus();
        using var input = new FakeInput();
        using var generator = new BackupGenerator(input, bus);

        generator.Poll();
        bus.Publish(Command("Start"));

        input.Sample = input.Sample with
        {
            Value = 15,
            TimestampUtc = input.Sample.TimestampUtc.AddSeconds(1)
        };
        generator.Poll();

        Assert.AreEqual("Running", generator.ControlState);
        Assert.AreEqual(15.0, generator.LastValidValue);
        Assert.AreEqual(LocalAlarmState.Alarm, generator.LocalAlarmState);
    }

    [TestMethod]
    public void DisposeRemovesCommandSubscription()
    {
        using var bus = new MessageBus();
        using var input = new FakeInput();
        using var generator = new BackupGenerator(input, bus);

        generator.Poll();
        generator.Dispose();

        int resultCount = 0;
        using var subscription =
            bus.Subscribe<CommandResult>(_ => resultCount++);

        bus.Publish(Command("Start"));

        Assert.AreEqual(0, resultCount);
        Assert.AreEqual("Stopped", generator.ControlState);
    }

    private static ControlCommand Command(string action) => new()
    {
        Source = "SCADAController",
        DeviceId = BackupGenerator.Id,
        CommandId = Guid.NewGuid(),
        Action = action
    };

    // Controlled input for unit tests; CSV integration is tested separately.
    private sealed class FakeInput : IInputSource
    {
        public InputSample Sample { get; set; } = new(
            BackupGenerator.Id,
            75.0,
            "%",
            OperatingStatus.Online,
            new DateTime(2026, 11, 8, 12, 0, 0, DateTimeKind.Utc));

        public InputSample ReadNext(string deviceId) => Sample;

        public void Reset() { }

        public void Dispose() { }
    }
}