using FiveStack.Controllers;
using FiveStack.Devices;
using FiveStack.Messaging;
using FiveStack.Simulation;

namespace FiveStack.Tests;

[TestClass]
public sealed class PressureSensorTests
{
    private static readonly DateTime Time = new(2026, 11, 9, 12, 0, 0, DateTimeKind.Utc);
    private sealed class Input : IInputSource
    {
        public InputSample Sample = new(PressureSensor.Id, 105, "kPa", OperatingStatus.Online, Time);
        public List<string> Requested = new();
        public InputSample ReadNext(string id) { Requested.Add(id); return Sample; }
        public void Reset() { }
        public void Dispose() { }
    }

    [TestMethod]
    [DataRow(0.0, LocalAlarmState.Alarm)]
    [DataRow(94.0, LocalAlarmState.Alarm)]
    [DataRow(95.0, LocalAlarmState.Normal)]
    [DataRow(105.0, LocalAlarmState.Normal)]
    [DataRow(115.0, LocalAlarmState.Normal)]
    [DataRow(116.0, LocalAlarmState.Alarm)]
    public void Poll_UsesFixedKpaBoundariesAndPublishesAgreedFields(double value, LocalAlarmState alarm)
    {
        using var bus = new MessageBus();
        using var input = new Input();
        input.Sample = input.Sample with { Value = value };
        var sensor = new PressureSensor(input, bus);
        TelemetryRecord? record = null;
        bus.Subscribe<TelemetryRecord>(r => record = r);
        sensor.Poll();
        Assert.IsNotNull(record);
        Assert.AreEqual(PressureSensor.Id, record.Source);
        Assert.AreEqual(PressureSensor.Id, record.DeviceId);
        Assert.AreEqual("kPa", record.Unit);
        Assert.AreEqual(value, record.Value);
        Assert.AreEqual(Time, record.TimestampUtc);
        Assert.AreEqual(OperatingStatus.Online, record.OperatingStatus);
        Assert.AreEqual(alarm, record.LocalAlarmState);
        Assert.AreEqual("", record.ControlState);
        Assert.AreEqual(value, sensor.LastValidValue);
        CollectionAssert.AreEqual(new[] { PressureSensor.Id }, input.Requested);
    }

    [TestMethod]
    [DataRow(-1.0)]
    [DataRow(double.NaN)]
    [DataRow(double.PositiveInfinity)]
    [DataRow(double.NegativeInfinity)]
    public void InvalidReading_ReportsFaultAndRetainsLastValidSample(double value)
    {
        using var bus = new MessageBus();
        using var input = new Input();
        var sensor = new PressureSensor(input, bus);
        TelemetryRecord? record = null;
        bus.Subscribe<TelemetryRecord>(r => record = r);
        sensor.Poll();
        input.Sample = input.Sample with { Value = value, TimestampUtc = Time.AddSeconds(1) };
        sensor.Poll();
        Assert.AreEqual(OperatingStatus.Fault, record!.OperatingStatus);
        Assert.IsNull(record.Value);
        Assert.AreEqual(LocalAlarmState.Unknown, record.LocalAlarmState);
        Assert.AreEqual(105.0, sensor.LastValidValue);
        Assert.AreEqual(Time, sensor.LastValidTimestampUtc);
    }

    [TestMethod]
    public void OnlineSampleWithNoValue_ReportsFault()
    {
        using var bus = new MessageBus();
        using var input = new Input();
        input.Sample = input.Sample with { Value = null };
        var sensor = new PressureSensor(input, bus);
        TelemetryRecord? record = null;
        bus.Subscribe<TelemetryRecord>(r => record = r);
        sensor.Poll();
        Assert.AreEqual(OperatingStatus.Fault, record!.OperatingStatus);
        Assert.IsNull(record.Value);
    }

    [TestMethod]
    [DataRow("OtherDevice", "kPa")]
    [DataRow("PressureSensor", "PSI")]
    public void MismatchedSourceOrUnit_ReportsFault(string id, string unit)
    {
        using var bus = new MessageBus();
        using var input = new Input();
        input.Sample = input.Sample with { DeviceId = id, Unit = unit };
        var sensor = new PressureSensor(input, bus);
        TelemetryRecord? record = null;
        bus.Subscribe<TelemetryRecord>(r => record = r);
        sensor.Poll();
        Assert.AreEqual(PressureSensor.Id, record!.DeviceId);
        Assert.AreEqual(OperatingStatus.Fault, record.OperatingStatus);
        Assert.IsNull(record.Value);
        Assert.AreEqual(LocalAlarmState.Unknown, sensor.LocalAlarmState);
    }

    [TestMethod]
    [DataRow(OperatingStatus.Offline)]
    [DataRow(OperatingStatus.Fault)]
    public void UnavailableSample_RetainsLastValidReadingAndRecovers(OperatingStatus status)
    {
        using var bus = new MessageBus();
        using var input = new Input();
        var sensor = new PressureSensor(input, bus);
        TelemetryRecord? record = null;
        bus.Subscribe<TelemetryRecord>(r => record = r);
        input.Sample = input.Sample with { Value = 116 };
        sensor.Poll();
        input.Sample = input.Sample with { Value = null, OperatingStatus = status, TimestampUtc = Time.AddSeconds(1) };
        sensor.Poll();
        Assert.AreEqual(status, record!.OperatingStatus);
        Assert.IsNull(record.Value);
        Assert.AreEqual(LocalAlarmState.Unknown, record.LocalAlarmState);
        Assert.AreEqual(116.0, sensor.LastValidValue);
        Assert.AreEqual(Time, sensor.LastValidTimestampUtc);
        input.Sample = input.Sample with { Value = 105, OperatingStatus = OperatingStatus.Online };
        sensor.Poll();
        Assert.AreEqual(LocalAlarmState.Normal, sensor.LocalAlarmState);
        Assert.AreEqual(105.0, sensor.LastValidValue);
        Assert.AreEqual(Time.AddSeconds(1), sensor.LastValidTimestampUtc);
    }

    [TestMethod]
    public void Controller_PollsSensorAndRejectsControlRequests()
    {
        using var bus = new MessageBus();
        using var input = new Input();
        var sensor = new PressureSensor(input, bus);
        using var controller = new SCADAController(bus, [sensor]);
        var results = new List<CommandResult>();
        controller.CommandCompleted += results.Add;
        controller.PollOnce();
        Assert.AreEqual(105.0, controller.GetLatestTelemetry(PressureSensor.Id)!.Value);
        var id = controller.SendCommand(PressureSensor.Id, "Lock");
        Assert.HasCount(1, results);
        Assert.AreEqual(id, results[0].CommandId);
        Assert.IsFalse(results[0].Accepted);
        StringAssert.Contains(results[0].Reason, "read-only");
        Assert.AreEqual(105.0, sensor.LastValidValue);
    }

    [TestMethod]
    public void CsvAndController_KeepDoorAndPressureCursorsIndependent()
    {
        string directory = Path.Combine(Path.GetTempPath(), "SITE07-Pressure-" + Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(directory);
        try
        {
            File.WriteAllLines(Path.Combine(directory, "PressureSensor.csv"),
                ["DeviceId,Value,Unit,Status", "PressureSensor,94,kPa,Online", "PressureSensor,95,kPa,Online", "PressureSensor,116,kPa,Online"]);
            File.WriteAllLines(Path.Combine(directory, "LabDoor.csv"),
                ["DeviceId,Value,Unit,Status", "LabDoor,90,%,Online", "LabDoor,19,%,Online"]);
            using var input = new SimulationDataReader(directory);
            using var bus = new MessageBus();
            var sensor = new PressureSensor(input, bus);
            using var door = new LabDoor(input, bus);
            using var controller = new SCADAController(bus, [door, sensor]);
            controller.PollOnce();
            Assert.AreEqual(LocalAlarmState.Alarm, sensor.LocalAlarmState);
            controller.PollOnce();
            Assert.AreEqual(LocalAlarmState.Normal, sensor.LocalAlarmState);
            sensor.Poll();
            Assert.AreEqual(116.0, sensor.LastValidValue);
            controller.PollOnce();
            Assert.AreEqual(94.0, controller.GetLatestTelemetry(PressureSensor.Id)!.Value);
            Assert.AreEqual(90.0, controller.GetLatestTelemetry(LabDoor.Id)!.Value);
            Assert.AreEqual("Locked", door.ControlState);
        }
        finally { Directory.Delete(directory, true); }
    }
}
