using FiveStack.Devices;
using FiveStack.Messaging;
using FiveStack.Simulation;

namespace FiveStack.Tests;

[TestClass]
public sealed class TemperatureSensorTests
{
    private static readonly DateTime Start = new(2026, 11, 9, 12, 0, 0, DateTimeKind.Utc);

    private static InputSample Online(double value, int second = 0) =>
        new("TemperatureSensor", value, "C", OperatingStatus.Online, Start.AddSeconds(second));

    private static InputSample Unavailable(OperatingStatus status, int second = 0) =>
        new("TemperatureSensor", null, "C", status, Start.AddSeconds(second), "no data");

    private static (TemperatureSensor Sensor, List<TelemetryRecord> Published) Create(params InputSample[] samples)
    {
        var bus = new MessageBus();
        var published = new List<TelemetryRecord>();
        bus.Subscribe<TelemetryRecord>(published.Add);
        return (new TemperatureSensor(new FakeInput(samples), bus), published);
    }

    [TestMethod]
    public void Replay_24_31_26_24_GivesNormalAlarmNormalNormal()
    {
        var (sensor, published) = Create(Online(24), Online(31), Online(26), Online(24));

        for (int i = 0; i < 4; i++)
        {
            sensor.Poll();
        }

        CollectionAssert.AreEqual(new double?[] { 24, 31, 26, 24 }, published.Select(p => p.Value).ToArray());
        CollectionAssert.AreEqual(
            new[] { LocalAlarmState.Normal, LocalAlarmState.Alarm, LocalAlarmState.Normal, LocalAlarmState.Normal },
            published.Select(p => p.LocalAlarmState).ToArray());
    }

    [TestMethod]
    [DataRow(29.0, LocalAlarmState.Normal)]
    [DataRow(30.0, LocalAlarmState.Normal)]
    [DataRow(30.01, LocalAlarmState.Alarm)]
    [DataRow(31.0, LocalAlarmState.Alarm)]
    [DataRow(-5.0, LocalAlarmState.Normal)]
    public void Poll_AlarmBoundary(double value, LocalAlarmState expected)
    {
        var (sensor, published) = Create(Online(value));

        sensor.Poll();

        Assert.AreEqual(expected, published[0].LocalAlarmState);
        Assert.AreEqual(expected, sensor.LocalAlarmState);
    }

    [TestMethod]
    [DataRow(OperatingStatus.Offline)]
    [DataRow(OperatingStatus.Fault)]
    public void Poll_OfflineOrFault_UnknownWithNoValue(OperatingStatus status)
    {
        var (sensor, published) = Create(Unavailable(status));

        sensor.Poll();

        Assert.IsNull(published[0].Value);
        Assert.AreEqual(status, published[0].OperatingStatus);
        Assert.AreEqual(LocalAlarmState.Unknown, published[0].LocalAlarmState);
    }

    [TestMethod]
    public void Poll_OnlineSampleWithoutFiniteValue_TreatedAsFault()
    {
        var samples = new[]
        {
            new InputSample("TemperatureSensor", null, "C", OperatingStatus.Online, Start),
            new InputSample("TemperatureSensor", double.NaN, "C", OperatingStatus.Online, Start),
            new InputSample("TemperatureSensor", double.PositiveInfinity, "C", OperatingStatus.Online, Start)
        };
        var (sensor, published) = Create(samples);

        for (int i = 0; i < 3; i++)
        {
            sensor.Poll();
        }

        Assert.IsTrue(published.All(p => p.Value is null));
        Assert.IsTrue(published.All(p => p.OperatingStatus == OperatingStatus.Fault));
        Assert.IsTrue(published.All(p => p.LocalAlarmState == LocalAlarmState.Unknown));
    }

    [TestMethod]
    public void Poll_ValidThenInvalid_KeepsLastValidReadingAndTime()
    {
        var (sensor, _) = Create(Online(31, second: 1), Unavailable(OperatingStatus.Fault, second: 2));

        sensor.Poll();
        sensor.Poll();

        Assert.AreEqual(31, sensor.LastValidValue);
        Assert.AreEqual(Start.AddSeconds(1), sensor.LastValidTimestampUtc);
        Assert.AreEqual(LocalAlarmState.Unknown, sensor.LocalAlarmState);
    }

    [TestMethod]
    public void Poll_RecoveryAfterFault_ReevaluatesAlarm()
    {
        var (sensor, published) = Create(Online(24), Unavailable(OperatingStatus.Fault), Online(35));

        sensor.Poll();
        sensor.Poll();
        sensor.Poll();

        Assert.AreEqual(LocalAlarmState.Alarm, published[2].LocalAlarmState);
        Assert.AreEqual(35, sensor.LastValidValue);
    }

    [TestMethod]
    public void Poll_SameValueTwice_PublishesTwoMessages()
    {
        var (sensor, published) = Create(Online(24), Online(24));

        sensor.Poll();
        sensor.Poll();

        Assert.HasCount(2, published);
        Assert.AreNotEqual(published[0].MessageId, published[1].MessageId);
    }

    [TestMethod]
    public void Poll_PublishesAgreedFields()
    {
        var (sensor, published) = Create(Online(24, second: 3));

        sensor.Poll();

        var message = published[0];
        Assert.AreEqual("TemperatureSensor", message.Source);
        Assert.AreEqual("TemperatureSensor", message.DeviceId);
        Assert.AreEqual("C", message.Unit);
        Assert.AreEqual("", message.ControlState);
        Assert.AreEqual(MessageType.Telemetry, message.MessageType);
        Assert.AreEqual(Start.AddSeconds(3), message.TimestampUtc);
        Assert.AreEqual(OperatingStatus.Online, message.OperatingStatus);
    }

    [TestMethod]
    public void Poll_ReadsOnlyItsOwnDevice()
    {
        var input = new FakeInput(Online(24));
        var sensor = new TemperatureSensor(input, new MessageBus());

        sensor.Poll();

        CollectionAssert.AreEqual(new[] { "TemperatureSensor" }, input.Requested);
    }

    [TestMethod]
    public void Command_AimedAtSensor_ProducesNoResult()
    {
        var bus = new MessageBus();
        var results = new List<CommandResult>();
        bus.Subscribe<CommandResult>(results.Add);
        _ = new TemperatureSensor(new FakeInput(Online(24)), bus);

        bus.Publish(new ControlCommand
        {
            Source = "SCADAController",
            DeviceId = "TemperatureSensor",
            CommandId = Guid.NewGuid(),
            Action = "Lock"
        });

        Assert.IsEmpty(results);
    }

    [TestMethod]
    public void Poll_WithAnotherDeviceFailing_StillPublishes()
    {
        string directory = Path.Combine(Path.GetTempPath(), "SITE07-TempTests-" + Guid.NewGuid());
        Directory.CreateDirectory(directory);
        try
        {
            File.WriteAllLines(Path.Combine(directory, "TemperatureSensor.csv"),
                ["DeviceId,Value,Unit,Status", "TemperatureSensor,24,C,Online", "TemperatureSensor,31,C,Online"]);
            // LabDoor.csv is deliberately missing.
            using var reader = new SimulationDataReader(directory);
            var bus = new MessageBus();
            var published = new List<TelemetryRecord>();
            bus.Subscribe<TelemetryRecord>(published.Add);
            var sensor = new TemperatureSensor(reader, bus);

            Assert.AreNotEqual(OperatingStatus.Online, reader.ReadNext("LabDoor").OperatingStatus);
            sensor.Poll();
            sensor.Poll();

            CollectionAssert.AreEqual(new double?[] { 24, 31 }, published.Select(p => p.Value).ToArray());
            Assert.AreEqual(LocalAlarmState.Alarm, published[1].LocalAlarmState);
        }
        finally
        {
            Directory.Delete(directory, recursive: true);
        }
    }

    [TestMethod]
    public void Constructor_NullDependencies_Throw()
    {
        Assert.Throws<ArgumentNullException>(() => new TemperatureSensor(null!, new MessageBus()));
        Assert.Throws<ArgumentNullException>(() => new TemperatureSensor(new FakeInput(), null!));
    }

    private sealed class FakeInput : IInputSource
    {
        private readonly Queue<InputSample> _samples;

        public FakeInput(params InputSample[] samples) => _samples = new Queue<InputSample>(samples);

        public List<string> Requested { get; } = new();

        public InputSample ReadNext(string deviceId)
        {
            Requested.Add(deviceId);
            return _samples.Dequeue();
        }

        public void Reset() { }

        public void Dispose() { }
    }
}
