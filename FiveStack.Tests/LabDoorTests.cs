using FiveStack.Controllers;
using FiveStack.Devices;
using FiveStack.Messaging;
using FiveStack.Simulation;

namespace FiveStack.Tests;

[TestClass]
public sealed class LabDoorTests
{
    private static readonly DateTime Time = new(2026, 11, 9, 12, 0, 0, DateTimeKind.Utc);

    private sealed class Input : IInputSource
    {
        public InputSample Sample = new(LabDoor.Id, 90, "%", OperatingStatus.Online, Time);
        public List<string> Requested = new();
        public InputSample ReadNext(string id) { Requested.Add(id); return Sample; }
        public void Reset() { }
        public void Dispose() { }
    }

    private static ControlCommand Command(string action, object? payload = null) => new()
    {
        Source = "SCADAController", DeviceId = LabDoor.Id,
        CommandId = Guid.NewGuid(), Action = action, Payload = payload
    };

    [TestMethod]
    public void StartsLockedAndCanRegisterWithController()
    {
        using var bus = new MessageBus();
        using var input = new Input();
        using var door = new LabDoor(input, bus);
        using var controller = new SCADAController(bus, [door]);
        Assert.AreEqual("Locked", door.ControlState);
        Assert.IsNull(door.LastValidValue);
        Assert.AreEqual(LocalAlarmState.Unknown, door.LocalAlarmState);
        controller.PollOnce();
        Assert.IsNotNull(controller.GetLatestTelemetry(LabDoor.Id));
    }

    [TestMethod]
    public void LockAndUnlock_PublishOneCorrelatedResultAndUpdatedTelemetry()
    {
        using var bus = new MessageBus();
        using var input = new Input();
        using var door = new LabDoor(input, bus);
        var results = new List<CommandResult>();
        var readings = new List<TelemetryRecord>();
        bus.Subscribe<CommandResult>(results.Add);
        bus.Subscribe<TelemetryRecord>(readings.Add);
        door.Poll();
        foreach (var action in new[] { "Unlock", "Lock", "Lock" })
        {
            results.Clear(); readings.Clear();
            var command = Command(action);
            bus.Publish(command);
            Assert.HasCount(1, results);
            Assert.HasCount(1, readings);
            Assert.IsTrue(results[0].Accepted);
            Assert.AreEqual(command.CommandId, results[0].CommandId);
            Assert.AreEqual(command.Action, results[0].Action);
            Assert.AreEqual(LabDoor.Id, results[0].DeviceId);
            var state = action == "Lock" ? "Locked" : "Unlocked";
            Assert.AreEqual(state, door.ControlState);
            Assert.AreEqual(state, results[0].ControlState);
            Assert.AreEqual(state, readings[0].ControlState);
            Assert.AreEqual(90.0, readings[0].Value);
        }
    }

    [TestMethod]
    [DataRow("Lock")]
    [DataRow("Unlock")]
    public void BeforeFirstPoll_RejectsCommand(string action)
    {
        using var bus = new MessageBus();
        using var input = new Input();
        using var door = new LabDoor(input, bus);
        CommandResult? result = null;
        bus.Subscribe<CommandResult>(r => result = r);
        bus.Publish(Command(action));
        Assert.IsNotNull(result);
        Assert.IsFalse(result.Accepted);
        Assert.IsFalse(string.IsNullOrWhiteSpace(result.Reason));
        Assert.AreEqual("Locked", door.ControlState);
    }

    [TestMethod]
    public void InvalidCommandsAndOtherTargets_DoNotChangeSetting()
    {
        using var bus = new MessageBus();
        using var input = new Input();
        using var door = new LabDoor(input, bus);
        var results = new List<CommandResult>();
        bus.Subscribe<CommandResult>(results.Add);
        door.Poll();
        foreach (var command in new[] { Command("Start"), Command("Unlock", 1) })
        {
            bus.Publish(command);
            Assert.IsFalse(results.Last().Accepted);
            Assert.AreEqual(command.CommandId, results.Last().CommandId);
            Assert.IsFalse(string.IsNullOrWhiteSpace(results.Last().Reason));
        }
        int before = results.Count;
        bus.Publish(Command("Unlock") with { DeviceId = "BackupGenerator" });
        Assert.HasCount(before, results);
        Assert.AreEqual("Locked", door.ControlState);
    }

    [TestMethod]
    [DataRow(0.0, LocalAlarmState.Alarm)]
    [DataRow(19.0, LocalAlarmState.Alarm)]
    [DataRow(20.0, LocalAlarmState.Normal)]
    [DataRow(100.0, LocalAlarmState.Normal)]
    public void Poll_PublishesHealthAndAlarmBoundary(double value, LocalAlarmState alarm)
    {
        using var bus = new MessageBus();
        using var input = new Input();
        input.Sample = input.Sample with { Value = value };
        using var door = new LabDoor(input, bus);
        TelemetryRecord? reading = null;
        bus.Subscribe<TelemetryRecord>(r => reading = r);
        door.Poll();
        Assert.IsNotNull(reading);
        Assert.AreEqual(LabDoor.Id, reading.Source);
        Assert.AreEqual(LabDoor.Id, reading.DeviceId);
        Assert.AreEqual("%", reading.Unit);
        Assert.AreEqual(value, reading.Value);
        Assert.AreEqual(Time, reading.TimestampUtc);
        Assert.AreEqual(OperatingStatus.Online, reading.OperatingStatus);
        Assert.AreEqual(alarm, reading.LocalAlarmState);
        CollectionAssert.AreEqual(new[] { LabDoor.Id }, input.Requested);
    }

    [TestMethod]
    [DataRow(OperatingStatus.Offline)]
    [DataRow(OperatingStatus.Fault)]
    public void UnavailableInput_BlocksCommandsRetainsLastValueAndRecovers(OperatingStatus status)
    {
        using var bus = new MessageBus();
        using var input = new Input();
        using var door = new LabDoor(input, bus);
        CommandResult? result = null;
        TelemetryRecord? reading = null;
        bus.Subscribe<CommandResult>(r => result = r);
        bus.Subscribe<TelemetryRecord>(r => reading = r);
        door.Poll(); bus.Publish(Command("Unlock"));
        input.Sample = input.Sample with { Value = null, OperatingStatus = status, TimestampUtc = Time.AddSeconds(1) };
        door.Poll(); bus.Publish(Command("Lock"));
        Assert.IsFalse(result!.Accepted);
        Assert.AreEqual("Unlocked", door.ControlState);
        Assert.IsNull(reading!.Value);
        Assert.AreEqual(status, reading.OperatingStatus);
        Assert.AreEqual(LocalAlarmState.Unknown, reading.LocalAlarmState);
        Assert.AreEqual(90.0, door.LastValidValue);
        Assert.AreEqual(Time, door.LastValidTimestampUtc);
        input.Sample = input.Sample with { Value = 80, OperatingStatus = OperatingStatus.Online };
        door.Poll(); bus.Publish(Command("Lock"));
        Assert.IsTrue(result.Accepted);
        Assert.AreEqual("Locked", door.ControlState);
    }

    [TestMethod]
    [DataRow(-1.0)]
    [DataRow(101.0)]
    [DataRow(double.NaN)]
    [DataRow(double.PositiveInfinity)]
    public void InvalidHealth_ReportsFaultAndRejectsCommand(double value)
    {
        using var bus = new MessageBus();
        using var input = new Input();
        input.Sample = input.Sample with { Value = value };
        using var door = new LabDoor(input, bus);
        TelemetryRecord? reading = null;
        CommandResult? result = null;
        bus.Subscribe<TelemetryRecord>(r => reading = r);
        bus.Subscribe<CommandResult>(r => result = r);
        door.Poll(); bus.Publish(Command("Unlock"));
        Assert.AreEqual(OperatingStatus.Fault, reading!.OperatingStatus);
        Assert.IsNull(reading.Value);
        Assert.AreEqual(LocalAlarmState.Unknown, reading.LocalAlarmState);
        Assert.IsFalse(result!.Accepted);
    }

    [TestMethod]
    [DataRow("OtherDevice", "%")]
    [DataRow("LabDoor", "kPa")]
    public void MismatchedSample_ReportsFault(string id, string unit)
    {
        using var bus = new MessageBus();
        using var input = new Input();
        input.Sample = input.Sample with { DeviceId = id, Unit = unit };
        using var door = new LabDoor(input, bus);
        TelemetryRecord? reading = null;
        bus.Subscribe<TelemetryRecord>(r => reading = r);
        door.Poll();
        Assert.AreEqual(OperatingStatus.Fault, reading!.OperatingStatus);
        Assert.IsNull(reading.Value);
    }

    [TestMethod]
    public void ThrowingResultSubscriber_DoesNotSkipTelemetry()
    {
        using var bus = new MessageBus();
        using var input = new Input();
        using var door = new LabDoor(input, bus);
        door.Poll();
        bus.Subscribe<CommandResult>(_ => throw new InvalidOperationException("result failed"));
        var readings = new List<TelemetryRecord>();
        bus.Subscribe<TelemetryRecord>(readings.Add);
        var error = Assert.Throws<AggregateException>(() => bus.Publish(Command("Unlock")));
        Assert.HasCount(1, readings);
        Assert.AreEqual("Unlocked", readings[0].ControlState);
        Assert.IsTrue(error.Flatten().InnerExceptions.Any(e => e.Message == "result failed"));
    }

    [TestMethod]
    public void Dispose_RemovesCommandSubscription()
    {
        using var bus = new MessageBus();
        using var input = new Input();
        using var door = new LabDoor(input, bus);
        door.Poll(); door.Dispose();
        int count = 0;
        bus.Subscribe<CommandResult>(_ => count++);
        bus.Publish(Command("Unlock"));
        Assert.AreEqual(0, count);
        Assert.AreEqual("Locked", door.ControlState);
    }

    [TestMethod]
    public void CsvAndController_LoopHealthWithoutOverwritingLockSetting()
    {
        string directory = Path.Combine(Path.GetTempPath(), "SITE07-Door-" + Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(directory);
        try
        {
            File.WriteAllLines(Path.Combine(directory, "LabDoor.csv"),
                ["DeviceId,Value,Unit,Status", "LabDoor,90,%,Online", "LabDoor,19,%,Online"]);
            using var input = new SimulationDataReader(directory);
            using var bus = new MessageBus();
            using var door = new LabDoor(input, bus);
            using var controller = new SCADAController(bus, [door]);
            controller.PollOnce();
            controller.SendCommand(LabDoor.Id, "Unlock");
            controller.PollOnce();
            Assert.AreEqual(19.0, controller.GetLatestTelemetry(LabDoor.Id)!.Value);
            Assert.AreEqual(LocalAlarmState.Alarm, door.LocalAlarmState);
            Assert.AreEqual("Unlocked", door.ControlState);
            controller.PollOnce();
            Assert.AreEqual(90.0, door.LastValidValue);
            Assert.AreEqual("Unlocked", door.ControlState);
        }
        finally { Directory.Delete(directory, true); }
    }
}
