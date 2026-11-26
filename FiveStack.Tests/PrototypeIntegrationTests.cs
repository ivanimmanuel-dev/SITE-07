using FiveStack.Alarms;
using FiveStack.Controllers;
using FiveStack.Devices;
using FiveStack.Messaging;

namespace FiveStack.Tests;

// Runs the whole Sprint 1 prototype (bus, reader, nine devices, controller) on the CSV
// files that ship with the application, the way the first flow in issue #13 describes.
[TestClass]
public sealed class PrototypeIntegrationTests
{
    private static readonly string[] DeviceIds =
    [
        "TemperatureSensor", "PressureSensor", "AirQualitySensor", "LabDoor",
        "VentilationUnit", "BackupGenerator", "EmergencyLighting", "FireSuppression", "AlarmSystem"
    ];

    private sealed class Capture
    {
        public List<TelemetryRecord> Telemetry { get; } = new();
        public List<CommandResult> Results { get; } = new();

        public Capture(SCADAController controller)
        {
            controller.TelemetryReceived += Telemetry.Add;
            controller.CommandCompleted += Results.Add;
        }

        public IEnumerable<TelemetryRecord> For(string device) => Telemetry.Where(t => t.DeviceId == device);
    }

    [TestMethod]
    public void Startup_BuildsNineDevicesOnOneBus()
    {
        using var host = new PrototypeHost(Fixtures.SimulationData);

        CollectionAssert.AreEquivalent(DeviceIds, host.Devices.Select(d => d.DeviceId).ToArray());
    }

    [TestMethod]
    public void OnePoll_EveryDeviceReportsOnTheController()
    {
        using var host = new PrototypeHost(Fixtures.SimulationData);

        host.Controller.PollOnce();

        foreach (var id in DeviceIds)
        {
            var latest = host.Controller.GetLatestTelemetry(id);
            Assert.IsNotNull(latest, $"{id} produced no telemetry.");
            Assert.AreEqual(OperatingStatus.Online, latest.OperatingStatus, id);
        }
    }

    [TestMethod]
    public void TemperatureReplay_24_31_26_24_WithAlarmOnlyAt31()
    {
        using var host = new PrototypeHost(Fixtures.SimulationData);
        var capture = new Capture(host.Controller);

        for (int i = 0; i < 4; i++) host.Controller.PollOnce();

        var temperature = capture.For("TemperatureSensor").ToList();
        CollectionAssert.AreEqual(new double?[] { 24, 31, 26, 24 }, temperature.Select(t => t.Value).ToArray());
        CollectionAssert.AreEqual(
            new[] { LocalAlarmState.Normal, LocalAlarmState.Alarm, LocalAlarmState.Normal, LocalAlarmState.Normal },
            temperature.Select(t => t.LocalAlarmState).ToArray());
    }

    [TestMethod]
    public void PressureAirQualityAndHealthBoundaries_FromTheShippedFiles()
    {
        using var host = new PrototypeHost(Fixtures.SimulationData);
        var capture = new Capture(host.Controller);

        for (int i = 0; i < 3; i++) host.Controller.PollOnce();

        // Pressure 105, 94, 105 kPa: only 94 is outside 95 to 115.
        CollectionAssert.AreEqual(
            new[] { LocalAlarmState.Normal, LocalAlarmState.Alarm, LocalAlarmState.Normal },
            capture.For("PressureSensor").Select(t => t.LocalAlarmState).ToArray());
        // Air quality 900, 1001, 900 ppm: only 1001 is above 1000.
        CollectionAssert.AreEqual(
            new[] { LocalAlarmState.Normal, LocalAlarmState.Alarm, LocalAlarmState.Normal },
            capture.For("AirQualitySensor").Select(t => t.LocalAlarmState).ToArray());
        // Health 100, 19, 100 percent: only 19 is below 20.
        CollectionAssert.AreEqual(
            new[] { LocalAlarmState.Normal, LocalAlarmState.Alarm, LocalAlarmState.Normal },
            capture.For("LabDoor").Select(t => t.LocalAlarmState).ToArray());
    }

    [TestMethod]
    public void LabDoor_StartsLocked_UnlockAndLockAreCorrelatedAndKeepTheSettingWhileHealthLoops()
    {
        using var host = new PrototypeHost(Fixtures.SimulationData);
        var capture = new Capture(host.Controller);
        host.Controller.PollOnce();
        Assert.AreEqual("Locked", capture.For("LabDoor").Last().ControlState);

        Guid unlockId = host.Controller.SendCommand("LabDoor", "Unlock");

        var unlock = capture.Results.Single(r => r.CommandId == unlockId);
        Assert.IsTrue(unlock.Accepted);
        Assert.AreEqual("Unlocked", unlock.ControlState);
        Assert.AreEqual("Unlocked", capture.For("LabDoor").Last().ControlState);

        // The next health rows (19 then 100) must not undo the operator's setting.
        host.Controller.PollOnce();
        host.Controller.PollOnce();
        Assert.IsTrue(capture.For("LabDoor").Skip(1).All(t => t.ControlState == "Unlocked"));

        Guid lockId = host.Controller.SendCommand("LabDoor", "Lock");

        var lockResult = capture.Results.Single(r => r.CommandId == lockId);
        Assert.IsTrue(lockResult.Accepted);
        Assert.AreEqual("Locked", capture.For("LabDoor").Last().ControlState);
    }

    [TestMethod]
    public void CommandBeforeAnyReading_IsRejectedWithTheSameCommandId()
    {
        using var host = new PrototypeHost(Fixtures.SimulationData);
        var capture = new Capture(host.Controller);

        Guid id = host.Controller.SendCommand("LabDoor", "Unlock");

        var result = capture.Results.Single(r => r.CommandId == id);
        Assert.IsFalse(result.Accepted);
        Assert.AreEqual("Locked", result.ControlState);
    }

    [TestMethod]
    public void RejectedRequests_ReadOnlySensorUnknownDeviceUnsupportedActionAndBadSpeed()
    {
        using var host = new PrototypeHost(Fixtures.SimulationData);
        var capture = new Capture(host.Controller);
        host.Controller.PollOnce();

        Guid sensor = host.Controller.SendCommand("TemperatureSensor", "Lock");
        Guid unknown = host.Controller.SendCommand("Elevator", "Lock");
        Guid action = host.Controller.SendCommand("LabDoor", "Open");
        Guid speed = host.Controller.SendCommand("VentilationUnit", "SetSpeed", 150);

        foreach (var id in new[] { sensor, unknown, action, speed })
        {
            Assert.IsFalse(capture.Results.Single(r => r.CommandId == id).Accepted);
        }
        Assert.AreEqual("Locked", host.Devices.OfType<LabDoor>().Single().ControlState);
        Assert.AreEqual("Manual 30%", host.Devices.OfType<VentilationUnit>().Single().ControlState);
    }

    [TestMethod]
    public void Ventilation_AutomaticFollowsTheShippedAirQualityFile()
    {
        using var host = new PrototypeHost(Fixtures.SimulationData);
        var fan = host.Devices.OfType<VentilationUnit>().Single();
        host.Controller.PollOnce();   // air quality 900 ppm
        Assert.IsTrue(CommandAccepted(host, "VentilationUnit", "SetMode", "Automatic"));
        Assert.AreEqual("Automatic 30%", fan.ControlState);

        host.Controller.PollOnce();   // 1001 ppm
        Assert.AreEqual("Automatic 80%", fan.ControlState);

        host.Controller.PollOnce();   // 900 ppm
        Assert.AreEqual("Automatic 30%", fan.ControlState);
    }

    [TestMethod]
    public void MissingFile_OneDeviceFaults_TheOthersKeepPublishing()
    {
        string directory = Path.Combine(Path.GetTempPath(), "SITE07-Host-" + Guid.NewGuid());
        Directory.CreateDirectory(directory);
        try
        {
            foreach (var id in DeviceIds.Where(id => id != "LabDoor"))
            {
                string unit = id switch { "TemperatureSensor" => "C", "PressureSensor" => "kPa", "AirQualitySensor" => "ppm", _ => "%" };
                File.WriteAllLines(Path.Combine(directory, id + ".csv"),
                    ["DeviceId,Value,Unit,Status", $"{id},50,{unit},Online"]);
            }
            using var host = new PrototypeHost(directory);
            var capture = new Capture(host.Controller);

            host.Controller.PollOnce();

            Assert.AreEqual(OperatingStatus.Fault, capture.For("LabDoor").Single().OperatingStatus);
            Assert.AreEqual(8, capture.Telemetry.Count(t => t.OperatingStatus == OperatingStatus.Online));
            Assert.IsFalse(CommandAccepted(host, "LabDoor", "Unlock", null));
        }
        finally
        {
            Directory.Delete(directory, recursive: true);
        }
    }

    [TestMethod]
    public void Shutdown_ReleasesEverythingAndIsSafeToRepeat()
    {
        var host = new PrototypeHost(Fixtures.SimulationData);
        var controller = host.Controller;
        host.Controller.PollOnce();

        host.Dispose();
        host.Dispose();

        Assert.Throws<ObjectDisposedException>(() => controller.PollOnce());
        Assert.Throws<ObjectDisposedException>(() => host.AlarmManager.Acknowledge());
        Assert.Throws<ObjectDisposedException>(() => host.AlarmManager.Reset());
    }

    [TestMethod]
    public async Task PollingLoop_PollsTheWholePrototypeEverySecondStyleCycles()
    {
        using var host = new PrototypeHost(Fixtures.SimulationData);
        var capture = new Capture(host.Controller);

        await PollingLoop.RunAsync(host.Controller.PollOnce, TimeSpan.FromMilliseconds(5), cycles: 4, onError: _ => Assert.Fail());

        Assert.AreEqual(4, capture.For("TemperatureSensor").Count());
        CollectionAssert.AreEqual(new double?[] { 24, 31, 26, 24 }, capture.For("TemperatureSensor").Select(t => t.Value).ToArray());
    }

    [TestMethod]
    public void RetainedAlarms_FollowAcknowledgeClearAndResetThroughTheController()
    {
        using var host = new PrototypeHost(Fixtures.SimulationData);
        host.Controller.PollOnce();
        Assert.AreEqual(AlarmSummary.Normal, host.AlarmManager.Summary);
        Assert.IsEmpty(host.AlarmManager.GetAlarms());

        host.Controller.PollOnce(); // All nine shipped files now contain an abnormal reading.
        Assert.AreEqual(AlarmSummary.Active, host.AlarmManager.Summary);
        CollectionAssert.AreEquivalent(DeviceIds,
            host.AlarmManager.GetAlarms().Select(a => a.DeviceId).ToArray());
        Assert.AreEqual("Active", host.Controller.GetLatestTelemetry(AlarmSystem.Id)!.ControlState);

        Assert.IsTrue(CommandAccepted(host, AlarmSystem.Id, "Acknowledge"));
        Assert.AreEqual(AlarmSummary.Acknowledged, host.AlarmManager.Summary);
        Assert.IsTrue(host.AlarmManager.GetAlarms().All(a => a.Acknowledged && a.ConditionActive));
        Assert.IsFalse(CommandAccepted(host, AlarmSystem.Id, "Reset"));
        Assert.AreEqual("Acknowledged", host.Controller.GetLatestTelemetry(AlarmSystem.Id)!.ControlState);

        host.Controller.PollOnce(); // Sources recover; their records remain until Reset.
        Assert.AreEqual(AlarmSummary.Cleared, host.AlarmManager.Summary);
        Assert.HasCount(9, host.AlarmManager.GetAlarms());
        Assert.AreEqual("Cleared", host.Controller.GetLatestTelemetry(AlarmSystem.Id)!.ControlState);
        Assert.IsTrue(CommandAccepted(host, AlarmSystem.Id, "Reset"));
        Assert.AreEqual(AlarmSummary.Normal, host.AlarmManager.Summary);
        Assert.IsEmpty(host.AlarmManager.GetAlarms());
        Assert.AreEqual("Normal", host.Controller.GetLatestTelemetry(AlarmSystem.Id)!.ControlState);
    }

    [TestMethod]
    public void AlarmCommands_BeforeFirstReadingAreRejected()
    {
        using var host = new PrototypeHost(Fixtures.SimulationData);
        Assert.IsFalse(CommandAccepted(host, AlarmSystem.Id, "Acknowledge"));
        Assert.IsFalse(CommandAccepted(host, AlarmSystem.Id, "Reset"));
    }

    [TestMethod]
    public void RecoveryWithoutAcknowledgement_KeepsAlarmsActiveAndBlocksReset()
    {
        using var host = new PrototypeHost(Fixtures.SimulationData);
        for (int i = 0; i < 3; i++) host.Controller.PollOnce();
        Assert.AreEqual(AlarmSummary.Active, host.AlarmManager.Summary);
        Assert.IsTrue(host.AlarmManager.GetAlarms().All(a => !a.ConditionActive && !a.Acknowledged));
        Assert.IsFalse(CommandAccepted(host, AlarmSystem.Id, "Reset"));
        Assert.IsTrue(CommandAccepted(host, AlarmSystem.Id, "Acknowledge"));
        Assert.AreEqual(AlarmSummary.Cleared, host.AlarmManager.Summary);
        Assert.IsTrue(CommandAccepted(host, AlarmSystem.Id, "Reset"));
    }

    private static bool CommandAccepted(PrototypeHost host, string device, string action, object? payload = null)
    {
        var results = new List<CommandResult>();
        host.Controller.CommandCompleted += results.Add;
        Guid id = host.Controller.SendCommand(device, action, payload);
        host.Controller.CommandCompleted -= results.Add;
        return results.Single(r => r.CommandId == id).Accepted;
    }
}
