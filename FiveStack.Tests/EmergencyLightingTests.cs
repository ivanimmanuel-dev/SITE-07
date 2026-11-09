using FiveStack.Devices;
using FiveStack.Messaging;
using FiveStack.Simulation;
using Microsoft.VisualStudio.TestTools.UnitTesting;

namespace FiveStack.Tests;

[TestClass]
public class EmergencyLightingTests
{
    [TestMethod]
    public void StartsOff()
    {
        using var bus = new MessageBus();
        using var input = new FakeInput();
        using var lighting = new EmergencyLighting(input, bus);

        Assert.AreEqual("Off", lighting.ControlState);
        Assert.IsNull(lighting.LastValidValue);
    }

    [TestMethod]
    public void OnAndOffPublishCorrelatedResultsAndTelemetry()
    {
        using var bus = new MessageBus();
        using var input = new FakeInput();
        using var lighting = new EmergencyLighting(input, bus);

        var results = new List<CommandResult>();
        var readings = new List<TelemetryRecord>();

        using var resultSubscription =
            bus.Subscribe<CommandResult>(results.Add);
        using var telemetrySubscription =
            bus.Subscribe<TelemetryRecord>(readings.Add);

        lighting.Poll();

        foreach (var action in new[] { "On", "Off" })
        {
            var command = Command(action);
            bus.Publish(command);

            var result = results.Last();

            Assert.IsTrue(result.Accepted);
            Assert.AreEqual(command.CommandId, result.CommandId);
            Assert.AreEqual(EmergencyLighting.Id, result.DeviceId);
            Assert.AreEqual(action, result.Action);
            Assert.AreEqual(action, result.ControlState);
            Assert.AreEqual(action, readings.Last().ControlState);
            Assert.AreEqual(75.0, readings.Last().Value);
        }

        Assert.HasCount(2, results);
        Assert.HasCount(3, readings);
    }

    [TestMethod]
    public void RepeatedOnIsAccepted()
    {
        using var bus = new MessageBus();
        using var input = new FakeInput();
        using var lighting = new EmergencyLighting(input, bus);

        var results = new List<CommandResult>();
        using var subscription =
            bus.Subscribe<CommandResult>(results.Add);

        lighting.Poll();
        bus.Publish(Command("On"));
        bus.Publish(Command("On"));

        Assert.HasCount(2, results);
        Assert.IsTrue(results.All(result => result.Accepted));
        Assert.AreEqual("On", lighting.ControlState);
    }

    [TestMethod]
    [DataRow(OperatingStatus.Offline)]
    [DataRow(OperatingStatus.Fault)]
    public void UnavailableInputRejectsCommandsAndPreservesState(
        OperatingStatus status)
    {
        using var bus = new MessageBus();
        using var input = new FakeInput();
        using var lighting = new EmergencyLighting(input, bus);

        CommandResult? result = null;
        using var subscription =
            bus.Subscribe<CommandResult>(message => result = message);

        lighting.Poll();
        bus.Publish(Command("On"));

        var previousValue = lighting.LastValidValue;
        var previousTime = lighting.LastValidTimestampUtc;

        input.Sample = input.Sample with
        {
            OperatingStatus = status,
            Value = null
        };

        lighting.Poll();
        bus.Publish(Command("Off"));

        Assert.IsNotNull(result);
        Assert.IsFalse(result.Accepted);
        Assert.IsFalse(string.IsNullOrWhiteSpace(result.Reason));
        Assert.AreEqual("On", lighting.ControlState);
        Assert.AreEqual(previousValue, lighting.LastValidValue);
        Assert.AreEqual(previousTime, lighting.LastValidTimestampUtc);
        Assert.AreEqual(
            LocalAlarmState.Unknown,
            lighting.LocalAlarmState);
    }

    [TestMethod]
    [DataRow(19.0, LocalAlarmState.Alarm)]
    [DataRow(20.0, LocalAlarmState.Normal)]
    [DataRow(100.0, LocalAlarmState.Normal)]
    public void BatteryAlarmUsesTwentyPercentBoundary(
        double battery, LocalAlarmState expected)
    {
        using var bus = new MessageBus();
        using var input = new FakeInput();

        input.Sample = input.Sample with { Value = battery };

        using var lighting = new EmergencyLighting(input, bus);

        lighting.Poll();

        Assert.AreEqual(expected, lighting.LocalAlarmState);
        Assert.AreEqual(battery, lighting.LastValidValue);
    }

    [TestMethod]
    [DataRow(-1.0)]
    [DataRow(101.0)]
    [DataRow(double.NaN)]
    [DataRow(double.PositiveInfinity)]
    public void InvalidBatteryProducesFault(double battery)
    {
        using var bus = new MessageBus();
        using var input = new FakeInput();

        input.Sample = input.Sample with { Value = battery };

        using var lighting = new EmergencyLighting(input, bus);

        TelemetryRecord? reading = null;
        using var subscription =
            bus.Subscribe<TelemetryRecord>(message => reading = message);

        lighting.Poll();

        Assert.IsNotNull(reading);
        Assert.AreEqual(
            OperatingStatus.Fault,
            reading.OperatingStatus);
        Assert.IsNull(reading.Value);
        Assert.IsNull(lighting.LastValidValue);
        Assert.AreEqual(
            LocalAlarmState.Unknown,
            lighting.LocalAlarmState);
    }

    [TestMethod]
    [DataRow("Activate", false)]
    [DataRow("On", true)]
    public void UnsupportedActionOrPayloadIsRejected(
        string action, bool hasPayload)
    {
        using var bus = new MessageBus();
        using var input = new FakeInput();
        using var lighting = new EmergencyLighting(input, bus);

        CommandResult? result = null;
        using var subscription =
            bus.Subscribe<CommandResult>(message => result = message);

        lighting.Poll();

        bus.Publish(Command(action) with
        {
            Payload = hasPayload ? 50 : null
        });

        Assert.IsNotNull(result);
        Assert.IsFalse(result.Accepted);
        Assert.IsFalse(string.IsNullOrWhiteSpace(result.Reason));
        Assert.AreEqual("Off", lighting.ControlState);
    }

    [TestMethod]
    public void CommandBeforeFirstPollIsRejected()
    {
        using var bus = new MessageBus();
        using var input = new FakeInput();
        using var lighting = new EmergencyLighting(input, bus);

        CommandResult? result = null;
        using var subscription =
            bus.Subscribe<CommandResult>(message => result = message);

        bus.Publish(Command("On"));

        Assert.IsNotNull(result);
        Assert.IsFalse(result.Accepted);
        Assert.AreEqual("Off", lighting.ControlState);
    }

    [TestMethod]
    public void CommandsForOtherDevicesAreIgnored()
    {
        using var bus = new MessageBus();
        using var input = new FakeInput();
        using var lighting = new EmergencyLighting(input, bus);

        int resultCount = 0;
        using var subscription =
            bus.Subscribe<CommandResult>(_ => resultCount++);

        lighting.Poll();

        bus.Publish(Command("Start") with
        {
            DeviceId = "BackupGenerator"
        });

        Assert.AreEqual(0, resultCount);
        Assert.AreEqual("Off", lighting.ControlState);
    }

    [TestMethod]
    public void BatteryPollingDoesNotOverwriteOnState()
    {
        using var bus = new MessageBus();
        using var input = new FakeInput();
        using var lighting = new EmergencyLighting(input, bus);

        lighting.Poll();
        bus.Publish(Command("On"));

        input.Sample = input.Sample with
        {
            Value = 15,
            TimestampUtc = input.Sample.TimestampUtc.AddSeconds(1)
        };

        lighting.Poll();

        Assert.AreEqual("On", lighting.ControlState);
        Assert.AreEqual(15.0, lighting.LastValidValue);
        Assert.AreEqual(
            LocalAlarmState.Alarm,
            lighting.LocalAlarmState);
    }

    [TestMethod]
    public void DisposeRemovesCommandSubscription()
    {
        using var bus = new MessageBus();
        using var input = new FakeInput();
        using var lighting = new EmergencyLighting(input, bus);

        lighting.Poll();
        lighting.Dispose();

        int resultCount = 0;
        using var subscription =
            bus.Subscribe<CommandResult>(_ => resultCount++);

        bus.Publish(Command("On"));

        Assert.AreEqual(0, resultCount);
        Assert.AreEqual("Off", lighting.ControlState);
    }

    private static ControlCommand Command(string action) => new()
    {
        Source = "SCADAController",
        DeviceId = EmergencyLighting.Id,
        CommandId = Guid.NewGuid(),
        Action = action
    };

    // Controlled input for unit tests.
    private sealed class FakeInput : IInputSource
    {
        public InputSample Sample { get; set; } = new(
            EmergencyLighting.Id,
            75.0,
            "%",
            OperatingStatus.Online,
            new DateTime(2026, 11, 8, 12, 0, 0, DateTimeKind.Utc));

        public InputSample ReadNext(string deviceId) => Sample;

        public void Reset() { }

        public void Dispose() { }
    }
}