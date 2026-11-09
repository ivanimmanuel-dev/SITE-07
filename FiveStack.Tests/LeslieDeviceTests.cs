using FiveStack.Controllers;
using FiveStack.Devices;
using FiveStack.Messaging;
using FiveStack.Simulation;

namespace FiveStack.Tests;

[TestClass]
public sealed class LeslieDeviceTests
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
    [DataRow(0.0, LocalAlarmState.Normal)]
    [DataRow(999.0, LocalAlarmState.Normal)]
    [DataRow(1000.0, LocalAlarmState.Normal)]
    [DataRow(1001.0, LocalAlarmState.Alarm)]
    public void AirQualityThresholdPublishesSourceAndReading(double value, LocalAlarmState alarm)
    {
        using var bus = new MessageBus();
        using var input = new Input(AirQualitySensor.Id, "ppm", value);
        var sensor = new AirQualitySensor(input, bus);
        TelemetryRecord? record = null;
        using var sub = bus.Subscribe<TelemetryRecord>(r => record = r);
        sensor.Poll();
        Assert.IsNotNull(record);
        Assert.AreEqual(AirQualitySensor.Id, record.Source);
        Assert.AreEqual(AirQualitySensor.Id, record.DeviceId);
        Assert.AreEqual(value, record.Value);
        Assert.AreEqual("ppm", record.Unit);
        Assert.AreEqual(alarm, record.LocalAlarmState);
        Assert.AreEqual(input.Sample.TimestampUtc, record.TimestampUtc);
    }

    [TestMethod]
    [DataRow(-1.0)]
    [DataRow(double.NaN)]
    [DataRow(double.PositiveInfinity)]
    [DataRow(double.NegativeInfinity)]
    public void AirQualityInvalidValueFaultsAndRetainsLastValidReading(double invalid)
    {
        using var bus = new MessageBus();
        using var input = new Input(AirQualitySensor.Id, "ppm", 850);
        var sensor = new AirQualitySensor(input, bus);
        TelemetryRecord? record = null;
        using var sub = bus.Subscribe<TelemetryRecord>(r => record = r);
        sensor.Poll();
        var time = sensor.LastValidTimestampUtc;
        input.Sample = input.Sample with { Value = invalid, TimestampUtc = DateTime.UtcNow.AddSeconds(1) };
        sensor.Poll();
        Assert.AreEqual(OperatingStatus.Fault, record!.OperatingStatus);
        Assert.IsNull(record.Value);
        Assert.AreEqual(LocalAlarmState.Unknown, sensor.LocalAlarmState);
        Assert.AreEqual(850.0, sensor.LastValidValue);
        Assert.AreEqual(time, sensor.LastValidTimestampUtc);
    }

    [TestMethod]
    [DataRow("wrong", "ppm", OperatingStatus.Online)]
    [DataRow("AirQualitySensor", "kPa", OperatingStatus.Online)]
    [DataRow("AirQualitySensor", "ppm", OperatingStatus.Offline)]
    [DataRow("AirQualitySensor", "ppm", OperatingStatus.Fault)]
    public void AirQualityRejectsUnavailableOrMismatchedSamplesAndRecovers(string id, string unit, OperatingStatus status)
    {
        using var bus = new MessageBus();
        using var input = new Input(AirQualitySensor.Id, "ppm", 1001);
        var sensor = new AirQualitySensor(input, bus);
        sensor.Poll();
        input.Sample = input.Sample with { DeviceId = id, Unit = unit, OperatingStatus = status };
        sensor.Poll();
        Assert.AreEqual(LocalAlarmState.Unknown, sensor.LocalAlarmState);
        Assert.AreEqual(1001.0, sensor.LastValidValue);
        input.Sample = input.Sample with { DeviceId = AirQualitySensor.Id, Unit = "ppm", OperatingStatus = OperatingStatus.Online, Value = 900 };
        sensor.Poll();
        Assert.AreEqual(LocalAlarmState.Normal, sensor.LocalAlarmState);
        Assert.AreEqual(900.0, sensor.LastValidValue);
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
