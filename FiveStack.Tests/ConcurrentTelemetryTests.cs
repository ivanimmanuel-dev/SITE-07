using FiveStack.Alarms;
using FiveStack.Controllers;
using FiveStack.Devices;
using FiveStack.Messaging;
using FiveStack.Simulation;

namespace FiveStack.Tests;

[TestClass]
public sealed class ConcurrentTelemetryTests
{
    [TestMethod]
    [DataRow("LabDoor", "Unlock", null, "Unlocked")]
    [DataRow("BackupGenerator", "Start", null, "Running")]
    [DataRow("EmergencyLighting", "On", null, "On")]
    [DataRow("FireSuppression", "Arm", null, "Armed")]
    [DataRow("VentilationUnit", "SetSpeed", 60, "Manual 60%")]
    [DataRow("AlarmSystem", "Acknowledge", null, "Acknowledged")]
    public void OlderPollCannotReplaceAcceptedCommandState(
        string id, string action, int? payload, string expected)
    {
        using var bus = new PausedPublicationBus(id);
        using var input = new OnlineInput();
        using var device = CreateDevice(id, input, bus);
        using var controller = new SCADAController(bus, [(IMonitoredDevice)device]);
        controller.PollOnce();

        bus.PauseNextTelemetry = true;
        var poll = Task.Run(controller.PollOnce);
        try
        {
            Assert.IsTrue(bus.Captured.Wait(TimeSpan.FromSeconds(5)), "Poll reached the publication barrier.");
            controller.SendCommand(id, action, payload);
            Assert.AreEqual(expected, controller.GetLatestTelemetry(id)!.ControlState);
        }
        finally
        {
            bus.Release.Set();
            poll.GetAwaiter().GetResult();
        }

        Assert.AreEqual(expected, controller.GetLatestTelemetry(id)!.ControlState,
            "An older poll must not roll back the state reported after an accepted command.");
    }


    [TestMethod]
    public void ControllerIgnoresOlderAndDuplicateUpdates()
    {
        using var bus = new MessageBus();
        using var input = new OnlineInput();
        using var door = new LabDoor(input, bus);
        using var controller = new SCADAController(bus, [door]);
        var latest = Sample(2, 100, LocalAlarmState.Normal) with { ControlState = "Unlocked" };
        bus.Publish(latest);
        bus.Publish(latest with { UpdateSequence = 1, ControlState = "Locked" });
        bus.Publish(latest with { ControlState = "Locked" });
        Assert.AreSame(latest, controller.GetLatestTelemetry(LabDoor.Id));
    }

    [TestMethod]
    public void OlderTelemetryCannotRaiseAnAlarmAfterANewerNormalReading()
    {
        using var bus = new MessageBus();
        using var alarms = new AlarmManager(bus);
        bus.Publish(Sample(2, 100, LocalAlarmState.Normal));
        bus.Publish(Sample(1, 10, LocalAlarmState.Alarm));
        Assert.IsEmpty(alarms.GetAlarms());
    }

    private static TelemetryRecord Sample(long sequence, double value, LocalAlarmState alarm) => new()
    {
        Source = LabDoor.Id, DeviceId = LabDoor.Id, Unit = "%",
        UpdateSequence = sequence, Value = value,
        OperatingStatus = OperatingStatus.Online, LocalAlarmState = alarm
    };


    private static IDisposable CreateDevice(string id, IInputSource input, IMessageBus bus) => id switch
    {
        LabDoor.Id => new LabDoor(input, bus),
        BackupGenerator.Id => new BackupGenerator(input, bus),
        EmergencyLighting.Id => new EmergencyLighting(input, bus),
        FireSuppression.Id => new FireSuppression(input, bus),
        VentilationUnit.Id => new VentilationUnit(input, bus),
        AlarmSystem.Id => new AlarmSystem(input, bus, new AlarmActions()),
        _ => throw new ArgumentOutOfRangeException(nameof(id))
    };

    private sealed class OnlineInput : IInputSource
    {
        public InputSample ReadNext(string id) => new(id, 100, "%", OperatingStatus.Online, DateTime.UtcNow);
        public void Reset() { }
        public void Dispose() { }
    }

    private sealed class AlarmActions : IAlarmActions
    {
        public AlarmSummary Summary { get; private set; } = AlarmSummary.Active;
        public IReadOnlyList<RetainedAlarm> GetAlarms() => [];
        public AlarmActionResult Acknowledge()
        {
            Summary = AlarmSummary.Acknowledged;
            return new(true);
        }
        public AlarmActionResult Reset()
        {
            Summary = AlarmSummary.Normal;
            return new(true);
        }
    }

    // Pauses a completed snapshot before delivery, reproducing a thread switch without a timing guess.
    private sealed class PausedPublicationBus(string target) : IMessageBus, IDisposable
    {
        private readonly MessageBus _inner = new();
        public bool PauseNextTelemetry;
        public ManualResetEventSlim Captured { get; } = new();
        public ManualResetEventSlim Release { get; } = new();

        public IDisposable Subscribe<T>(Action<T> handler) where T : Message => _inner.Subscribe(handler);

        public void Publish<T>(T message) where T : Message
        {
            if (message is TelemetryRecord sample && sample.DeviceId == target && PauseNextTelemetry)
            {
                PauseNextTelemetry = false;
                Captured.Set();
                if (!Release.Wait(TimeSpan.FromSeconds(5)))
                    throw new TimeoutException("Telemetry publication was not released.");
            }
            _inner.Publish(message);
        }

        public void Dispose()
        {
            _inner.Dispose();
            Captured.Dispose();
            Release.Dispose();
        }
    }
}
