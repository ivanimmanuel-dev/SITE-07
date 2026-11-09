using FiveStack.Alarms;
using FiveStack.Controllers;
using FiveStack.Devices;
using FiveStack.Messaging;
using FiveStack.Simulation;

namespace FiveStack.Tests;

[TestClass]
public sealed class AlarmFlowTests
{
    private static readonly DateTime Time = new(2026, 11, 9, 12, 0, 0, DateTimeKind.Utc);
    private static readonly string[] Ids = ["LabDoor", "VentilationUnit", "BackupGenerator", "EmergencyLighting",
        "FireSuppression", "AlarmSystem", "TemperatureSensor", "PressureSensor", "AirQualitySensor"];

    private static TelemetryRecord Sample(string id, double? value = null,
        LocalAlarmState alarm = LocalAlarmState.Normal, OperatingStatus status = OperatingStatus.Online) => new()
    {
        Source = id, DeviceId = id, TimestampUtc = Time,
        Unit = id == "TemperatureSensor" ? "C" : id == "PressureSensor" ? "kPa" : id == "AirQualitySensor" ? "ppm" : "%",
        Value = value ?? (id == "TemperatureSensor" ? 24 : id == "PressureSensor" ? 105 : id == "AirQualitySensor" ? 500 : 90),
        OperatingStatus = status, LocalAlarmState = alarm
    };

    private static void SeedAll(MessageBus bus, string? except = null)
    {
        foreach (var id in Ids.Where(id => id != except)) bus.Publish(Sample(id));
    }

    private sealed class Input : IInputSource
    {
        public InputSample Sample = new(AlarmSystem.Id, 90, "%", OperatingStatus.Online, Time);
        public InputSample ReadNext(string deviceId) { Assert.AreEqual(AlarmSystem.Id, deviceId); return Sample; }
        public void Reset() { }
        public void Dispose() { }
    }

    private sealed class Rig : IDisposable
    {
        public MessageBus Bus = new();
        public Input Input = new();
        public AlarmManager Manager;
        public AlarmSystem Device;
        public SCADAController Controller;
        public List<AlarmEvent> Events = new();
        public List<CommandResult> Results = new();
        public List<TelemetryRecord> Readings = new();
        public Rig()
        {
            Manager = new(Bus);
            Device = new(Input, Bus, Manager);
            Controller = new(Bus, [Device]);
            Bus.Subscribe<AlarmEvent>(Events.Add);
            Bus.Subscribe<CommandResult>(Results.Add);
            Bus.Subscribe<TelemetryRecord>(r => { if (r.DeviceId == AlarmSystem.Id) Readings.Add(r); });
        }
        public void Ready() { SeedAll(Bus); Device.Poll(); }
        public CommandResult Send(string action, object? payload = null)
        {
            var id = Controller.SendCommand(AlarmSystem.Id, action, payload);
            var result = Results.Last();
            Assert.AreEqual(id, result.CommandId);
            Assert.AreEqual(action, result.Action);
            Assert.AreEqual(AlarmSystem.Id, result.DeviceId);
            return result;
        }
        public void Dispose() { Controller.Dispose(); Device.Dispose(); Manager.Dispose(); Input.Dispose(); Bus.Dispose(); }
    }

    [TestMethod]
    [DataRow("Acknowledge")]
    [DataRow("Reset")]
    public void BeforeFirstPoll_CommandsAreRejected(string action)
    {
        using var r = new Rig();
        Assert.AreEqual("Normal", r.Device.ControlState);
        Assert.AreEqual(LocalAlarmState.Unknown, r.Device.LocalAlarmState);
        Assert.IsFalse(r.Send(action).Accepted);
        Assert.IsEmpty(r.Readings);
        Assert.IsEmpty(r.Manager.GetAlarms());
    }

    [TestMethod]
    [DataRow(0.0, LocalAlarmState.Alarm)]
    [DataRow(19.0, LocalAlarmState.Alarm)]
    [DataRow(20.0, LocalAlarmState.Normal)]
    [DataRow(100.0, LocalAlarmState.Normal)]
    public void SignalHealth_UsesTwentyPercentBoundary(double value, LocalAlarmState alarm)
    {
        using var r = new Rig();
        r.Input.Sample = r.Input.Sample with { Value = value };
        r.Controller.PollOnce();
        var record = r.Controller.GetLatestTelemetry(AlarmSystem.Id)!;
        Assert.AreEqual(value, record.Value);
        Assert.AreEqual("%", record.Unit);
        Assert.AreEqual(AlarmSystem.Id, record.Source);
        Assert.AreEqual(Time, record.TimestampUtc);
        Assert.AreEqual(alarm, record.LocalAlarmState);
        Assert.AreEqual(value < 20 ? "Active" : "Normal", record.ControlState);
    }

    [TestMethod]
    [DataRow(-1.0)]
    [DataRow(101.0)]
    [DataRow(double.NaN)]
    [DataRow(double.PositiveInfinity)]
    [DataRow(double.NegativeInfinity)]
    public void InvalidSignalHealth_ReportsFaultAndKeepsLastValidSample(double value)
    {
        using var r = new Rig(); r.Ready();
        r.Input.Sample = r.Input.Sample with { Value = value, TimestampUtc = Time.AddSeconds(1) };
        r.Device.Poll();
        Assert.AreEqual(OperatingStatus.Fault, r.Readings.Last().OperatingStatus);
        Assert.IsNull(r.Readings.Last().Value);
        Assert.AreEqual(LocalAlarmState.Unknown, r.Device.LocalAlarmState);
        Assert.AreEqual(90.0, r.Device.LastValidValue);
        Assert.AreEqual(Time, r.Device.LastValidTimestampUtc);
        Assert.IsFalse(r.Send("Acknowledge").Accepted);
    }

    [TestMethod]
    [DataRow("OtherDevice", "%")]
    [DataRow("AlarmSystem", "ppm")]
    public void WrongIdentityOrUnit_IsFault(string id, string unit)
    {
        using var r = new Rig();
        r.Input.Sample = r.Input.Sample with { DeviceId = id, Unit = unit };
        r.Device.Poll();
        Assert.AreEqual(OperatingStatus.Fault, r.Readings.Last().OperatingStatus);
        Assert.IsNull(r.Readings.Last().Value);
        Assert.IsFalse(r.Send("Reset").Accepted);
    }

    [TestMethod]
    public void NullOnlineValue_IsFault()
    {
        using var r = new Rig();
        r.Input.Sample = r.Input.Sample with { Value = null };
        r.Device.Poll();
        Assert.AreEqual(OperatingStatus.Fault, r.Readings.Last().OperatingStatus);
        Assert.IsNull(r.Readings.Last().Value);
    }

    [TestMethod]
    [DataRow(OperatingStatus.Offline)]
    [DataRow(OperatingStatus.Fault)]
    public void UnavailableAlarmSystem_RejectsActionsWithoutChangingRetainedAlarms(OperatingStatus status)
    {
        using var r = new Rig(); r.Ready();
        r.Bus.Publish(Sample("TemperatureSensor", 31, LocalAlarmState.Alarm));
        r.Input.Sample = r.Input.Sample with { Value = null, OperatingStatus = status };
        r.Device.Poll();
        var before = r.Manager.GetAlarms().ToArray();
        Assert.IsFalse(r.Send("Acknowledge").Accepted);
        Assert.IsFalse(r.Send("Reset").Accepted);
        CollectionAssert.AreEqual(before, r.Manager.GetAlarms().ToArray());
        Assert.AreEqual(status, r.Readings.Last().OperatingStatus);
        Assert.IsNull(r.Readings.Last().Value);
        Assert.AreEqual(90.0, r.Device.LastValidValue);
        r.Input.Sample = r.Input.Sample with { Value = 80, OperatingStatus = OperatingStatus.Online };
        r.Device.Poll();
        Assert.IsTrue(r.Send("Acknowledge").Accepted);
    }

    [TestMethod]
    public void ControllerActions_FollowActiveAcknowledgedClearedNormalLifecycle()
    {
        using var r = new Rig(); r.Ready();
        r.Bus.Publish(Sample("TemperatureSensor", 31, LocalAlarmState.Alarm));
        Assert.AreEqual("Active", r.Device.ControlState);
        Assert.AreEqual(LocalAlarmState.Normal, r.Device.LocalAlarmState);
        Assert.IsFalse(r.Send("Reset").Accepted);
        Assert.IsTrue(r.Send("Acknowledge").Accepted);
        Assert.AreEqual("Acknowledged", r.Readings.Last().ControlState);
        Assert.IsFalse(r.Send("Reset").Accepted);
        Assert.IsTrue(r.Manager.GetAlarms().Single().ConditionActive);
        r.Bus.Publish(Sample("TemperatureSensor", 24));
        r.Device.Poll();
        Assert.AreEqual("Cleared", r.Controller.GetLatestTelemetry(AlarmSystem.Id)!.ControlState);
        Assert.IsTrue(r.Send("Reset").Accepted);
        Assert.AreEqual("Normal", r.Readings.Last().ControlState);
        Assert.IsEmpty(r.Manager.GetAlarms());
        CollectionAssert.AreEqual(new[] { AlarmLifecycle.Raised, AlarmLifecycle.Acknowledged,
            AlarmLifecycle.ConditionCleared, AlarmLifecycle.Reset }, r.Events.Select(e => e.Lifecycle).ToArray());
        Assert.IsTrue(r.Events.All(e => e.Source == nameof(AlarmManager) && e.DeviceId == "TemperatureSensor"
            && e.SourceDeviceId == "TemperatureSensor" && e.ConditionId == AlarmManager.ReadingCondition
            && e.MessageId != Guid.Empty && e.TimestampUtc.Kind == DateTimeKind.Utc));
    }

    [TestMethod]
    public void ClearBeforeAcknowledgement_StaysActiveAndBlocksReset()
    {
        using var r = new Rig(); r.Ready();
        r.Bus.Publish(Sample("TemperatureSensor", 31, LocalAlarmState.Alarm));
        r.Bus.Publish(Sample("TemperatureSensor", 24));
        Assert.AreEqual(AlarmSummary.Active, r.Manager.Summary);
        var before = r.Manager.GetAlarms().Single();
        StringAssert.Contains(r.Send("Reset").Reason, "Acknowledge");
        Assert.AreEqual(before, r.Manager.GetAlarms().Single());
        Assert.IsTrue(r.Send("Acknowledge").Accepted);
        Assert.AreEqual(AlarmSummary.Cleared, r.Manager.Summary);
        Assert.IsTrue(r.Send("Reset").Accepted);
    }

    [TestMethod]
    public void DuplicateSamplesAndRepeatedActions_DoNotCreateDuplicateLifecycleEvents()
    {
        using var r = new Rig(); r.Ready();
        var sample = Sample("TemperatureSensor", 31, LocalAlarmState.Alarm);
        r.Bus.Publish(sample); r.Bus.Publish(sample);
        Assert.HasCount(1, r.Manager.GetAlarms());
        Assert.HasCount(1, r.Events);
        r.Send("Acknowledge"); r.Send("Acknowledge");
        Assert.HasCount(2, r.Events);
        r.Bus.Publish(Sample("TemperatureSensor", 24));
        r.Send("Reset");
        int count = r.Events.Count;
        Assert.IsTrue(r.Send("Reset").Accepted);
        Assert.IsTrue(r.Send("Acknowledge").Accepted);
        Assert.HasCount(count, r.Events);
    }

    [TestMethod]
    public void RecurringOrNewCondition_ReturnsSummaryToActive()
    {
        using var r = new Rig(); r.Ready();
        r.Bus.Publish(Sample("TemperatureSensor", 31, LocalAlarmState.Alarm));
        r.Send("Acknowledge");
        r.Bus.Publish(Sample("TemperatureSensor", 24));
        r.Bus.Publish(Sample("TemperatureSensor", 31, LocalAlarmState.Alarm));
        Assert.AreEqual(AlarmSummary.Active, r.Manager.Summary);
        Assert.IsFalse(r.Manager.GetAlarms().Single().Acknowledged);
        Assert.HasCount(2, r.Events.Where(e => e.Lifecycle == AlarmLifecycle.Raised).ToArray());
        r.Send("Acknowledge");
        r.Bus.Publish(Sample("PressureSensor", 94, LocalAlarmState.Alarm));
        Assert.AreEqual(AlarmSummary.Active, r.Manager.Summary);
        Assert.HasCount(2, r.Manager.GetAlarms());
    }

    [TestMethod]
    public void InputFault_IsSeparateAndCannotClearAnExistingReadingAlarm()
    {
        using var r = new Rig(); r.Ready();
        r.Bus.Publish(Sample("TemperatureSensor", 31, LocalAlarmState.Alarm));
        r.Bus.Publish(Sample("TemperatureSensor", status: OperatingStatus.Fault,
            alarm: LocalAlarmState.Unknown) with { Value = null });
        Assert.HasCount(2, r.Manager.GetAlarms());
        Assert.IsTrue(r.Manager.GetAlarms().All(a => a.ConditionActive));
        r.Bus.Publish(Sample("TemperatureSensor", 31, LocalAlarmState.Alarm));
        Assert.IsFalse(r.Manager.GetAlarms().Single(a => a.ConditionId == AlarmManager.InputFaultCondition).ConditionActive);
        Assert.IsTrue(r.Manager.GetAlarms().Single(a => a.ConditionId == AlarmManager.ReadingCondition).ConditionActive);
        r.Bus.Publish(Sample("TemperatureSensor", 24));
        r.Send("Acknowledge");
        Assert.IsTrue(r.Send("Reset").Accepted);
    }

    [TestMethod]
    public void Reset_RequiresAllNineValidSourcesAndIgnoresUnknownDevices()
    {
        using var bus = new MessageBus();
        using var manager = new AlarmManager(bus);
        SeedAll(bus, "PressureSensor");
        bus.Publish(Sample("UnknownDevice"));
        var result = manager.Reset();
        Assert.IsFalse(result.Accepted);
        StringAssert.Contains(result.Reason, "nine");
        Assert.IsEmpty(manager.GetAlarms());
        bus.Publish(Sample("PressureSensor"));
        Assert.IsTrue(manager.Reset().Accepted);
    }

    [TestMethod]
    [DataRow("PressureSensor", "PSI", 105.0)]
    [DataRow("LabDoor", "%", 101.0)]
    [DataRow("AirQualitySensor", "ppm", -1.0)]
    [DataRow("TemperatureSensor", "C", double.NaN)]
    public void ManagerTreatsInvalidOnlineTelemetryAsInputFault(string id, string unit, double value)
    {
        using var bus = new MessageBus(); using var manager = new AlarmManager(bus);
        SeedAll(bus);
        bus.Publish(Sample(id, value) with { Unit = unit });
        var retained = manager.GetAlarms().Single();
        Assert.AreEqual(id, retained.DeviceId);
        Assert.AreEqual(AlarmManager.InputFaultCondition, retained.ConditionId);
        Assert.IsFalse(manager.Reset().Accepted);
    }

    [TestMethod]
    public void UnsupportedActionsPayloadsAndOtherTargets_LeaveManagerUnchanged()
    {
        using var r = new Rig(); r.Ready();
        r.Bus.Publish(Sample("TemperatureSensor", 31, LocalAlarmState.Alarm));
        var before = r.Manager.GetAlarms().ToArray();
        Assert.IsFalse(r.Send("Start").Accepted);
        Assert.IsFalse(r.Send("Acknowledge", true).Accepted);
        CollectionAssert.AreEqual(before, r.Manager.GetAlarms().ToArray());
        int count = r.Results.Count;
        r.Bus.Publish(new ControlCommand { Source = "Test", DeviceId = "OtherDevice",
            CommandId = Guid.NewGuid(), Action = "Acknowledge" });
        Assert.HasCount(count, r.Results);
    }

    [TestMethod]
    [DataRow("event", "Acknowledge")]
    [DataRow("result", "Acknowledge")]
    [DataRow("telemetry", "Acknowledge")]
    [DataRow("event", "Reset")]
    [DataRow("result", "Reset")]
    [DataRow("telemetry", "Reset")]
    public void SubscriberFailure_StillDeliversAcceptedActionResultAndTelemetry(string type, string action)
    {
        using var r = new Rig(); r.Ready();
        r.Bus.Publish(Sample("TemperatureSensor", 31, LocalAlarmState.Alarm));
        if (action == "Reset")
        {
            r.Send("Acknowledge");
            r.Bus.Publish(Sample("TemperatureSensor", 24));
        }
        var failure = new InvalidOperationException("subscriber failed");
        if (type == "event") r.Bus.Subscribe<AlarmEvent>(_ => throw failure);
        if (type == "result") r.Bus.Subscribe<CommandResult>(_ => throw failure);
        if (type == "telemetry") r.Bus.Subscribe<TelemetryRecord>(_ => throw failure);
        r.Results.Clear(); r.Readings.Clear();
        var error = Assert.Throws<AggregateException>(() => r.Controller.SendCommand(AlarmSystem.Id, action));
        Assert.Contains(failure, error.Flatten().InnerExceptions);
        Assert.HasCount(1, r.Results);
        Assert.IsTrue(r.Results[0].Accepted);
        Assert.HasCount(1, r.Readings);
        Assert.AreEqual(action == "Reset" ? "Normal" : "Acknowledged", r.Readings[0].ControlState);
    }

    [TestMethod]
    public void RepeatedSummaryTelemetry_DoesNotRaiseAnotherSourceAlarm()
    {
        using var r = new Rig(); r.Ready();
        r.Input.Sample = r.Input.Sample with { Value = 19 };
        r.Device.Poll();
        Assert.AreEqual("Active", r.Controller.GetLatestTelemetry(AlarmSystem.Id)!.ControlState);
        Assert.HasCount(1, r.Events);
        r.Send("Acknowledge");
        for (int i = 0; i < 10; i++) r.Device.Poll();
        Assert.HasCount(2, r.Events);
        Assert.HasCount(1, r.Manager.GetAlarms());
        Assert.AreEqual("Acknowledged", r.Device.ControlState);
        Assert.AreEqual(LocalAlarmState.Alarm, r.Device.LocalAlarmState);
    }

    [TestMethod]
    public void ReturnedAlarmSnapshotsCannotChangeRetainedState()
    {
        using var r = new Rig(); r.Ready();
        r.Bus.Publish(Sample("TemperatureSensor", 31, LocalAlarmState.Alarm));
        var snapshot = (RetainedAlarm[])r.Manager.GetAlarms();
        snapshot[0] = snapshot[0] with { Acknowledged = true };
        Assert.IsFalse(r.Manager.GetAlarms().Single().Acknowledged);
    }

    [TestMethod]
    public void Dispose_RemovesDeviceAndManagerSubscriptions()
    {
        using var r = new Rig(); r.Ready();
        r.Device.Dispose(); r.Manager.Dispose();
        r.Bus.Publish(Sample("TemperatureSensor", 31, LocalAlarmState.Alarm));
        int count = r.Results.Count;
        r.Bus.Publish(new ControlCommand { Source = "Test", DeviceId = AlarmSystem.Id,
            CommandId = Guid.NewGuid(), Action = "Acknowledge" });
        Assert.HasCount(count, r.Results);
        Assert.IsEmpty(r.Manager.GetAlarms());
    }

    [TestMethod]
    public void ConcurrentTelemetryAndAcknowledgement_KeepOneRecordPerCondition()
    {
        using var bus = new MessageBus(); using var manager = new AlarmManager(bus);
        SeedAll(bus);
        Parallel.Invoke(
            () => { for (int i = 0; i < 100; i++) bus.Publish(Sample("TemperatureSensor", i % 2 == 0 ? 31 : 24,
                i % 2 == 0 ? LocalAlarmState.Alarm : LocalAlarmState.Normal)); },
            () => { for (int i = 0; i < 100; i++) Assert.IsTrue(manager.Acknowledge().Accepted); });
        Assert.HasCount(1, manager.GetAlarms());
        Assert.AreEqual("TemperatureSensor", manager.GetAlarms().Single().DeviceId);
    }

    [TestMethod]
    public void RealNineDeviceCsvFlow_AcknowledgesClearsAndResets()
    {
        string directory = Path.Combine(Path.GetTempPath(), "SITE07-Alarms-" + Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(directory);
        try
        {
            foreach (var id in Ids)
            {
                var sample = Sample(id);
                var rows = new List<string> { "DeviceId,Value,Unit,Status" };
                if (id == "TemperatureSensor") rows.Add("TemperatureSensor,31,C,Online");
                rows.Add($"{id},{sample.Value},{sample.Unit},Online");
                File.WriteAllLines(Path.Combine(directory, id + ".csv"), rows);
            }
            using var bus = new MessageBus(); using var input = new SimulationDataReader(directory);
            using var manager = new AlarmManager(bus);
            using var door = new LabDoor(input, bus); using var fan = new VentilationUnit(input, bus);
            using var generator = new BackupGenerator(input, bus); using var lighting = new EmergencyLighting(input, bus);
            using var suppression = new FireSuppression(input, bus); using var alarms = new AlarmSystem(input, bus, manager);
            var temperature = new TemperatureSensor(input, bus); var pressure = new PressureSensor(input, bus);
            var air = new AirQualitySensor(input, bus);
            using var controller = new SCADAController(bus, [door, fan, generator, lighting, suppression, temperature, pressure, air, alarms]);
            var results = new List<CommandResult>(); controller.CommandCompleted += results.Add;
            controller.PollOnce();
            Assert.AreEqual("Active", controller.GetLatestTelemetry(AlarmSystem.Id)!.ControlState);
            controller.SendCommand(AlarmSystem.Id, "Acknowledge");
            Assert.IsTrue(results.Last().Accepted);
            Assert.AreEqual(AlarmSummary.Acknowledged, manager.Summary);
            controller.PollOnce();
            Assert.AreEqual(AlarmSummary.Cleared, manager.Summary);
            controller.SendCommand(AlarmSystem.Id, "Reset");
            Assert.IsTrue(results.Last().Accepted);
            Assert.AreEqual("Normal", controller.GetLatestTelemetry(AlarmSystem.Id)!.ControlState);
            Assert.IsEmpty(manager.GetAlarms());
        }
        finally { Directory.Delete(directory, true); }
    }
}
