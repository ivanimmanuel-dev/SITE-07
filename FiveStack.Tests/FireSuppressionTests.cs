using FiveStack.Controllers;
using FiveStack.Devices;
using FiveStack.Messaging;
using FiveStack.Simulation;

namespace FiveStack.Tests;

[TestClass]
public sealed class FireSuppressionTests
{
    private sealed class Input(string id, string unit, double value) : IInputSource
    {
        public InputSample Sample = new(id, value, unit, OperatingStatus.Online, DateTime.UtcNow);
        public InputSample ReadNext(string deviceId) => Sample;
        public void Reset() { }
        public void Dispose() { }
    }

    private static ControlCommand Command(string action, object? payload = null) => new()
    {
        Source = "Test", DeviceId = FireSuppression.Id, CommandId = Guid.NewGuid(),
        Action = action, Payload = payload
    };

    [TestMethod]
    [DataRow("Arm", "Armed")]
    [DataRow("Activate", "Activated")]
    public void AcceptedActionPublishesTelemetryWhenResultSubscriberThrows(string action, string expectedState)
    {
        using var bus = new MessageBus();
        using var input = new Input(FireSuppression.Id, "%", 90);
        using var device = new FireSuppression(input, bus);
        device.Poll();
        if (action == "Activate")
        {
            bus.Publish(Command("Arm"));
        }

        var failure = new InvalidOperationException("Result subscriber failed.");
        var results = new List<CommandResult>();
        var readings = new List<TelemetryRecord>();
        using var throwing = bus.Subscribe<CommandResult>(_ => throw failure);
        using var resultSubscription = bus.Subscribe<CommandResult>(results.Add);
        using var telemetrySubscription = bus.Subscribe<TelemetryRecord>(readings.Add);
        var command = Command(action);

        var error = Assert.ThrowsExactly<AggregateException>(() => bus.Publish(command));

        var errors = error.Flatten().InnerExceptions;
        Assert.HasCount(1, errors);
        Assert.AreSame(failure, errors[0]);
        Assert.HasCount(1, results);
        Assert.IsTrue(results[0].Accepted);
        Assert.AreEqual(command.CommandId, results[0].CommandId);
        Assert.AreEqual(action, results[0].Action);
        Assert.AreEqual(expectedState, results[0].ControlState);
        Assert.HasCount(1, readings);
        Assert.AreEqual(FireSuppression.Id, readings[0].DeviceId);
        Assert.AreEqual(expectedState, readings[0].ControlState);
        Assert.AreEqual(90.0, readings[0].Value);
        Assert.AreEqual(input.Sample.TimestampUtc, readings[0].TimestampUtc);
        Assert.AreEqual(expectedState, device.ControlState);
    }

    [TestMethod]
    public void SuppressionConfirmationCancellationAndRestartFollowSrs()
    {
        using var bus = new MessageBus();
        using var input = new Input(FireSuppression.Id, "%", 90);
        using var device = new FireSuppression(input, bus);
        using var controller = new SCADAController(bus, [device]);
        var actions = new FireSuppressionActions(controller);
        var commands = new List<ControlCommand>();
        var results = new List<CommandResult>();
        using var c = bus.Subscribe<ControlCommand>(commands.Add);
        using var r = bus.Subscribe<CommandResult>(results.Add);
        Assert.AreEqual("Disarmed", device.ControlState);
        controller.PollOnce();
        var armId = actions.Arm();
        Assert.AreEqual(armId, results.Last().CommandId);
        Assert.AreEqual("Armed", device.ControlState);
        Assert.IsNull(actions.RequestActivation(() => false));
        Assert.HasCount(1, commands);
        Assert.AreEqual("Armed", device.ControlState);
        var activationId = actions.RequestActivation(() => true);
        Assert.HasCount(2, commands);
        Assert.AreEqual(activationId, results.Last().CommandId);
        Assert.IsTrue(results.Last().Accepted);
        Assert.AreEqual("Activated", device.ControlState);
        foreach (var action in new[] { "Arm", "Activate" })
        {
            bus.Publish(Command(action));
            Assert.IsFalse(results.Last().Accepted);
            Assert.AreEqual("Activated", device.ControlState);
        }
        input.Sample = input.Sample with { Value = 19 };
        device.Poll();
        Assert.AreEqual("Activated", device.ControlState);
        Assert.AreEqual(LocalAlarmState.Alarm, device.LocalAlarmState);
        using var restartBus = new MessageBus();
        using var restarted = new FireSuppression(input, restartBus);
        Assert.AreEqual("Disarmed", restarted.ControlState);
    }

    [TestMethod]
    public void SuppressionRejectsDisarmedUnconfirmedUnsupportedAndUnpolledCommands()
    {
        using var bus = new MessageBus();
        using var input = new Input(FireSuppression.Id, "%", 90);
        using var device = new FireSuppression(input, bus);
        var results = new List<CommandResult>();
        using var sub = bus.Subscribe<CommandResult>(results.Add);
        bus.Publish(Command("Arm"));
        Assert.IsFalse(results.Last().Accepted);
        device.Poll();
        foreach (var command in new[] { Command("Activate"), Command("Start"), Command("Arm", 1) })
        {
            bus.Publish(command);
            Assert.IsFalse(results.Last().Accepted);
            Assert.AreEqual(command.CommandId, results.Last().CommandId);
            Assert.IsFalse(string.IsNullOrWhiteSpace(results.Last().Reason));
            Assert.AreEqual("Disarmed", device.ControlState);
        }
        bus.Publish(Command("Arm"));
        foreach (var payload in new object?[] { true, false, "true", 1 })
        {
            bus.Publish(Command("Activate", payload));
            Assert.IsFalse(results.Last().Accepted);
            Assert.AreEqual("Armed", device.ControlState);
        }
        var count = results.Count;
        bus.Publish(Command("Arm") with { DeviceId = "OtherDevice" });
        Assert.HasCount(count, results);
        device.Dispose();
        bus.Publish(Command("Activate"));
        Assert.HasCount(count, results);
    }

    [TestMethod]
    [DataRow(19.0, LocalAlarmState.Alarm)]
    [DataRow(20.0, LocalAlarmState.Normal)]
    [DataRow(100.0, LocalAlarmState.Normal)]
    public void SuppressionAgentLevelDoesNotOverwriteArmedState(double value, LocalAlarmState alarm)
    {
        using var bus = new MessageBus();
        using var input = new Input(FireSuppression.Id, "%", 90);
        using var device = new FireSuppression(input, bus);
        device.Poll();
        bus.Publish(Command("Arm"));
        input.Sample = input.Sample with { Value = value };
        device.Poll();
        Assert.AreEqual("Armed", device.ControlState);
        Assert.AreEqual(value, device.LastValidValue);
        Assert.AreEqual(alarm, device.LocalAlarmState);
    }

    [TestMethod]
    [DataRow(-1.0, OperatingStatus.Online)]
    [DataRow(101.0, OperatingStatus.Online)]
    [DataRow(double.NaN, OperatingStatus.Online)]
    [DataRow(double.PositiveInfinity, OperatingStatus.Online)]
    [DataRow(90.0, OperatingStatus.Offline)]
    [DataRow(90.0, OperatingStatus.Fault)]
    public void SuppressionUnavailableInputRejectsActivationWithoutChangingState(double value, OperatingStatus status)
    {
        using var bus = new MessageBus();
        using var input = new Input(FireSuppression.Id, "%", 90);
        using var device = new FireSuppression(input, bus);
        CommandResult? result = null;
        using var sub = bus.Subscribe<CommandResult>(r => result = r);
        device.Poll();
        bus.Publish(Command("Arm"));
        var time = device.LastValidTimestampUtc;
        input.Sample = input.Sample with { Value = value, OperatingStatus = status };
        device.Poll();
        bus.Publish(Command("Activate"));
        Assert.IsFalse(result!.Accepted);
        Assert.AreEqual("Armed", device.ControlState);
        Assert.AreEqual(90.0, device.LastValidValue);
        Assert.AreEqual(time, device.LastValidTimestampUtc);
        Assert.AreEqual(LocalAlarmState.Unknown, device.LocalAlarmState);
        input.Sample = input.Sample with { Value = 80, OperatingStatus = OperatingStatus.Online };
        device.Poll();
        bus.Publish(Command("Activate"));
        Assert.IsTrue(result.Accepted);
    }
}
