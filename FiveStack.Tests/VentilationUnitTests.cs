using System.Collections.Concurrent;
using FiveStack.Devices;
using FiveStack.Messaging;
using FiveStack.Simulation;

namespace FiveStack.Tests;

[TestClass]
public sealed class VentilationUnitTests
{
    private static readonly DateTime Start = new(2026, 11, 9, 12, 0, 0, DateTimeKind.Utc);

    private sealed class Rig
    {
        public MessageBus Bus { get; } = new();
        public FakeInput Input { get; } = new();
        public VentilationUnit Unit { get; }
        // Everything the unit published, in order.
        public ConcurrentQueue<Message> Published { get; } = new();

        // A ready rig has already polled one healthy sample, so the unit accepts commands.
        // Pass false to test the unit before its first poll.
        public Rig(bool ready = true)
        {
            Bus.Subscribe<CommandResult>(Record);
            Bus.Subscribe<TelemetryRecord>(Record);
            Unit = new VentilationUnit(Input, Bus);
            if (ready)
            {
                Fan(FanOnline(100));
                Published.Clear();
            }
        }

        private void Record(Message message)
        {
            if (message.Source == "VentilationUnit")
            {
                Published.Enqueue(message);
            }
        }

        public IEnumerable<CommandResult> Results => Published.OfType<CommandResult>();
        public IEnumerable<TelemetryRecord> Telemetry => Published.OfType<TelemetryRecord>();

        public CommandResult Send(string action, object? payload, string device = "VentilationUnit")
        {
            var command = new ControlCommand
            {
                Source = "SCADAController",
                DeviceId = device,
                CommandId = Guid.NewGuid(),
                Action = action,
                Payload = payload
            };
            int before = Results.Count();
            Bus.Publish(command);
            Assert.AreEqual(before + 1, Results.Count(), "Expected exactly one result for the command.");
            var result = Results.Last();
            Assert.AreEqual(command.CommandId, result.CommandId);
            Assert.AreEqual(action, result.Action);
            Assert.AreEqual("VentilationUnit", result.DeviceId);
            return result;
        }

        public void Air(double? ppm, OperatingStatus status = OperatingStatus.Online, string unit = "ppm") =>
            Bus.Publish(new TelemetryRecord
            {
                Source = "AirQualitySensor",
                DeviceId = "AirQualitySensor",
                Value = ppm,
                Unit = unit,
                OperatingStatus = status,
                LocalAlarmState = LocalAlarmState.Normal
            });

        public void Fan(InputSample sample)
        {
            Input.Add(sample);
            Unit.Poll();
        }
    }

    private static InputSample FanOnline(double value, int second = 0) =>
        new("VentilationUnit", value, "%", OperatingStatus.Online, Start.AddSeconds(second));

    private static InputSample FanDown(OperatingStatus status, int second = 0) =>
        new("VentilationUnit", null, "%", status, Start.AddSeconds(second), "no data");

    // A unit that has polled one healthy sample, so it has real data to report.
    private static Rig AutomaticAt(double ppm)
    {
        var rig = new Rig();
        rig.Fan(FanOnline(100));
        rig.Air(ppm);
        Assert.IsTrue(rig.Send("SetMode", "Automatic").Accepted);
        return rig;
    }

    [TestMethod]
    public void Startup_IsManualAt30Percent()
    {
        var rig = new Rig();

        Assert.AreEqual("Manual 30%", rig.Unit.ControlState);
        Assert.AreEqual("VentilationUnit", rig.Unit.DeviceId);
    }

    [TestMethod]
    [DataRow(0)]
    [DataRow(100)]
    [DataRow(45)]
    public void SetSpeed_ValidWholeNumber_Accepted(int speed)
    {
        var rig = new Rig();

        var result = rig.Send("SetSpeed", speed);

        Assert.IsTrue(result.Accepted);
        Assert.AreEqual($"Manual {speed}%", result.ControlState);
        Assert.AreEqual($"Manual {speed}%", rig.Unit.ControlState);
    }

    [TestMethod]
    public void SetSpeed_WholeValuedDouble_Accepted()
    {
        var rig = new Rig();

        var result = rig.Send("SetSpeed", 45.0);

        Assert.IsTrue(result.Accepted);
        Assert.AreEqual("Manual 45%", rig.Unit.ControlState);
    }

    [TestMethod]
    public void SetSpeed_Invalid_RejectedAndLastSpeedKept()
    {
        var rig = new Rig();
        rig.Send("SetSpeed", 55);
        object?[] bad = { -1, 101, 45.5, "abc", "", null, double.NaN, double.PositiveInfinity, 1_000_000_000_000L };

        foreach (var payload in bad)
        {
            var result = rig.Send("SetSpeed", payload);

            Assert.IsFalse(result.Accepted, $"Payload {payload ?? "null"} should be rejected.");
            Assert.IsFalse(string.IsNullOrEmpty(result.Reason));
            Assert.AreEqual("Manual 55%", result.ControlState);
        }
        Assert.AreEqual("Manual 55%", rig.Unit.ControlState);
    }

    [TestMethod]
    public void UnknownAction_RejectedWithSameCommandId()
    {
        var rig = new Rig();

        var result = rig.Send("Lock", null);

        Assert.IsFalse(result.Accepted);
        Assert.AreEqual("Manual 30%", rig.Unit.ControlState);
    }

    [TestMethod]
    public void CommandForAnotherDevice_IsIgnored()
    {
        var rig = new Rig();

        rig.Bus.Publish(new ControlCommand
        {
            Source = "SCADAController",
            DeviceId = "LabDoor",
            CommandId = Guid.NewGuid(),
            Action = "SetSpeed",
            Payload = 90
        });

        Assert.IsEmpty(rig.Published);
        Assert.AreEqual("Manual 30%", rig.Unit.ControlState);
    }

    [TestMethod]
    public void Automatic_At1000ThenAbove_Gives30Then80()
    {
        var rig = AutomaticAt(1000);
        Assert.AreEqual("Automatic 30%", rig.Unit.ControlState);

        rig.Air(1001);

        Assert.AreEqual("Automatic 80%", rig.Unit.ControlState);
    }

    [TestMethod]
    public void Automatic_AboveThreshold_SpeedChangeIsPublishedAsTelemetry()
    {
        var rig = AutomaticAt(900);
        int before = rig.Telemetry.Count();

        rig.Air(1001);

        Assert.HasCount(before + 1, rig.Telemetry.ToArray());
        Assert.AreEqual("Automatic 80%", rig.Telemetry.Last().ControlState);
    }

    [TestMethod]
    public void Automatic_ReadingThatDoesNotChangeSpeed_PublishesNothing()
    {
        var rig = AutomaticAt(900);
        int before = rig.Published.Count;

        rig.Air(950);

        Assert.HasCount(before, rig.Published);
    }

    [TestMethod]
    public void Automatic_WithNoReading_RejectedAndUnchanged()
    {
        var rig = new Rig();

        var result = rig.Send("SetMode", "Automatic");

        Assert.IsFalse(result.Accepted);
        Assert.AreEqual("Manual 30%", rig.Unit.ControlState);
    }

    [TestMethod]
    public void Automatic_WithOfflineOrFaultReading_Rejected()
    {
        var rig = new Rig();
        rig.Air(null, OperatingStatus.Fault);

        Assert.IsFalse(rig.Send("SetMode", "Automatic").Accepted);

        rig.Air(500, OperatingStatus.Offline);

        Assert.IsFalse(rig.Send("SetMode", "Automatic").Accepted);
        Assert.AreEqual("Manual 30%", rig.Unit.ControlState);
    }

    [TestMethod]
    [DataRow(double.NaN, "ppm")]
    [DataRow(double.PositiveInfinity, "ppm")]
    [DataRow(double.NegativeInfinity, "ppm")]
    [DataRow(-1.0, "ppm")]
    [DataRow(500.0, "%")]
    [DataRow(500.0, "kPa")]
    public void Automatic_WithOnlineButInvalidReading_Rejected(double value, string unit)
    {
        var rig = new Rig();
        rig.Air(value, OperatingStatus.Online, unit);

        var result = rig.Send("SetMode", "Automatic");

        Assert.IsFalse(result.Accepted);
        Assert.AreEqual("Manual 30%", result.ControlState);
    }

    [TestMethod]
    public void Automatic_OnlineReadingWithNullValue_Rejected()
    {
        var rig = new Rig();
        rig.Air(null, OperatingStatus.Online);

        Assert.IsFalse(rig.Send("SetMode", "Automatic").Accepted);
    }

    [TestMethod]
    [DataRow(double.NaN, "ppm")]
    [DataRow(double.PositiveInfinity, "ppm")]
    [DataRow(-1.0, "ppm")]
    [DataRow(500.0, "%")]
    public void Automatic_InvalidReadingWhileRunning_HoldsSpeedAndShowsInputUnavailable(double value, string unit)
    {
        var rig = AutomaticAt(1500);
        Assert.AreEqual("Automatic 80%", rig.Unit.ControlState);

        rig.Air(value, OperatingStatus.Online, unit);

        Assert.AreEqual("Automatic 80%, Input unavailable", rig.Unit.ControlState);
        Assert.AreEqual("Automatic 80%, Input unavailable", rig.Telemetry.Last().ControlState);
    }

    [TestMethod]
    public void Automatic_InputFaultThenValidReading_HoldsThenFollowsAgain()
    {
        var rig = AutomaticAt(1500);

        rig.Air(null, OperatingStatus.Fault);
        Assert.AreEqual("Automatic 80%, Input unavailable", rig.Unit.ControlState);

        rig.Air(900);
        Assert.AreEqual("Automatic 30%", rig.Unit.ControlState);
    }

    [TestMethod]
    public void Automatic_InputUnavailableMessageRepeated_PublishesOnlyOnce()
    {
        var rig = AutomaticAt(1500);
        rig.Air(null, OperatingStatus.Fault);
        int before = rig.Published.Count;

        rig.Air(null, OperatingStatus.Fault);

        Assert.HasCount(before, rig.Published);
    }

    [TestMethod]
    public void Automatic_ZeroPpm_IsValid()
    {
        var rig = AutomaticAt(1500);

        rig.Air(0);

        Assert.AreEqual("Automatic 30%", rig.Unit.ControlState);
    }

    [TestMethod]
    public void SetSpeed_InAutomatic_RejectedAndSpeedUnchanged()
    {
        var rig = AutomaticAt(1500);

        var result = rig.Send("SetSpeed", 45);

        Assert.IsFalse(result.Accepted);
        Assert.AreEqual("Automatic 80%", rig.Unit.ControlState);
    }

    [TestMethod]
    public void SwitchAutomaticToManualThenSetSpeed_Shows45()
    {
        var rig = AutomaticAt(1500);

        Assert.IsTrue(rig.Send("SetMode", "Manual").Accepted);
        Assert.IsTrue(rig.Send("SetSpeed", 45).Accepted);

        Assert.AreEqual("Manual 45%", rig.Unit.ControlState);
    }

    [TestMethod]
    public void SwitchToManualWithoutSettingSpeed_KeepsCurrentSpeed()
    {
        var rig = AutomaticAt(1500);

        rig.Send("SetMode", "Manual");

        Assert.AreEqual("Manual 80%", rig.Unit.ControlState);
    }

    [TestMethod]
    public void Manual_IgnoresAirQualityChanges()
    {
        var rig = new Rig();
        rig.Send("SetSpeed", 45);
        int before = rig.Published.Count;

        rig.Air(1500);
        rig.Air(null, OperatingStatus.Offline);

        Assert.AreEqual("Manual 45%", rig.Unit.ControlState);
        Assert.HasCount(before, rig.Published);
    }

    [TestMethod]
    [DataRow("manual")]
    [DataRow("Auto")]
    [DataRow("")]
    [DataRow(null)]
    public void SetMode_InvalidPayload_Rejected(string? mode)
    {
        var rig = new Rig();
        rig.Air(500);

        var result = rig.Send("SetMode", mode);

        Assert.IsFalse(result.Accepted);
        Assert.AreEqual("Manual 30%", rig.Unit.ControlState);
    }

    [TestMethod]
    public void SetMode_WrongPayloadType_Rejected()
    {
        var rig = new Rig();

        Assert.IsFalse(rig.Send("SetMode", 1).Accepted);
    }

    [TestMethod]
    public void RepeatedSpeedOrMode_Accepted()
    {
        var rig = new Rig();

        Assert.IsTrue(rig.Send("SetSpeed", 30).Accepted);
        Assert.IsTrue(rig.Send("SetMode", "Manual").Accepted);
        Assert.AreEqual("Manual 30%", rig.Unit.ControlState);
    }

    [TestMethod]
    public void AcceptedCommand_PublishesResultThenTelemetry()
    {
        var rig = new Rig();
        rig.Fan(FanOnline(75));
        rig.Published.Clear();

        rig.Send("SetSpeed", 45);

        Assert.HasCount(2, rig.Published);
        Assert.IsInstanceOfType<CommandResult>(rig.Published.ElementAt(0));
        var telemetry = (TelemetryRecord)rig.Published.ElementAt(1);
        Assert.AreEqual("Manual 45%", telemetry.ControlState);
    }

    [TestMethod]
    public void TelemetryAfterCommand_RepeatsLastSampleWithItsOwnTimestamp()
    {
        var rig = new Rig();
        rig.Fan(FanOnline(75, second: 4));

        rig.Send("SetSpeed", 45);

        var telemetry = rig.Telemetry.Last();
        Assert.AreEqual(75, telemetry.Value);
        Assert.AreEqual(Start.AddSeconds(4), telemetry.TimestampUtc);
        Assert.AreEqual(OperatingStatus.Online, telemetry.OperatingStatus);
        Assert.AreEqual(LocalAlarmState.Normal, telemetry.LocalAlarmState);
        Assert.AreEqual("Manual 45%", telemetry.ControlState);
    }

    [TestMethod]
    public void TelemetryAfterAirQualityChange_RepeatsLastSampleWithItsOwnTimestamp()
    {
        var rig = AutomaticAt(500);
        rig.Fan(FanOnline(18, second: 7));

        rig.Air(1500);

        var telemetry = rig.Telemetry.Last();
        Assert.AreEqual("Automatic 80%", telemetry.ControlState);
        Assert.AreEqual(18, telemetry.Value);
        Assert.AreEqual(Start.AddSeconds(7), telemetry.TimestampUtc);
        Assert.AreEqual(LocalAlarmState.Alarm, telemetry.LocalAlarmState);
    }

    [TestMethod]
    public void AirQualityChangeWhileFanOffline_ReportsOfflineWithNoValue()
    {
        var rig = AutomaticAt(1500);
        rig.Fan(FanDown(OperatingStatus.Offline, second: 9));

        rig.Air(null, OperatingStatus.Fault);

        var telemetry = rig.Telemetry.Last();
        Assert.AreEqual(OperatingStatus.Offline, telemetry.OperatingStatus);
        Assert.IsNull(telemetry.Value);
        Assert.AreEqual(LocalAlarmState.Unknown, telemetry.LocalAlarmState);
        Assert.AreEqual(Start.AddSeconds(9), telemetry.TimestampUtc);
        Assert.AreEqual("Automatic 80%, Input unavailable", telemetry.ControlState);
    }

    [TestMethod]
    [DataRow(OperatingStatus.Offline)]
    [DataRow(OperatingStatus.Fault)]
    public void AirQualityChangeAfterValidFan70ThenUnavailableFan_KeepsStatusAndHasNoOldValue(OperatingStatus status)
    {
        var rig = new Rig();
        rig.Fan(FanOnline(70, second: 1));
        rig.Air(1500);
        Assert.IsTrue(rig.Send("SetMode", "Automatic").Accepted);
        rig.Fan(FanDown(status, second: 2));

        rig.Air(500);

        var telemetry = rig.Telemetry.Last();
        Assert.AreEqual("Automatic 30%", telemetry.ControlState);
        Assert.AreEqual(status, telemetry.OperatingStatus);
        Assert.IsNull(telemetry.Value);
        Assert.AreEqual(Start.AddSeconds(2), telemetry.TimestampUtc);
        // The old reading is still available separately for the stale display.
        Assert.AreEqual(70, rig.Unit.LastValidValue);
        Assert.AreEqual(Start.AddSeconds(1), rig.Unit.LastValidTimestampUtc);
    }

    [TestMethod]
    public void ThrowingResultSubscriber_StillPublishesTelemetryAndKeepsErrorVisible()
    {
        var rig = new Rig();
        rig.Fan(FanOnline(75));
        rig.Bus.Subscribe<CommandResult>(_ => throw new InvalidOperationException("result handler failed"));
        int telemetryBefore = rig.Telemetry.Count();

        var error = Assert.Throws<AggregateException>(() => rig.Bus.Publish(new ControlCommand
        {
            Source = "SCADAController",
            DeviceId = "VentilationUnit",
            CommandId = Guid.NewGuid(),
            Action = "SetSpeed",
            Payload = 45
        }));

        Assert.AreEqual("Manual 45%", rig.Unit.ControlState);
        Assert.HasCount(telemetryBefore + 1, rig.Telemetry.ToArray());
        Assert.AreEqual("Manual 45%", rig.Telemetry.Last().ControlState);
        Assert.IsTrue(ContainsMessage(error, "result handler failed"));
    }

    [TestMethod]
    public void ThrowingTelemetrySubscriber_StillPublishesResultAndKeepsErrorVisible()
    {
        var rig = new Rig();
        rig.Fan(FanOnline(75));
        rig.Bus.Subscribe<TelemetryRecord>(_ => throw new InvalidOperationException("telemetry handler failed"));
        int resultsBefore = rig.Results.Count();

        var error = Assert.Throws<AggregateException>(() => rig.Bus.Publish(new ControlCommand
        {
            Source = "SCADAController",
            DeviceId = "VentilationUnit",
            CommandId = Guid.NewGuid(),
            Action = "SetSpeed",
            Payload = 45
        }));

        Assert.HasCount(resultsBefore + 1, rig.Results.ToArray());
        Assert.IsTrue(rig.Results.Last().Accepted);
        Assert.IsTrue(ContainsMessage(error, "telemetry handler failed"));
    }

    [TestMethod]
    public void ThrowingResultSubscriber_RejectedCommand_PublishesNoTelemetryButKeepsErrorVisible()
    {
        var rig = new Rig();
        rig.Fan(FanOnline(75));
        rig.Bus.Subscribe<CommandResult>(_ => throw new InvalidOperationException("result handler failed"));
        int telemetryBefore = rig.Telemetry.Count();

        var error = Assert.Throws<AggregateException>(() => rig.Bus.Publish(new ControlCommand
        {
            Source = "SCADAController",
            DeviceId = "VentilationUnit",
            CommandId = Guid.NewGuid(),
            Action = "SetSpeed",
            Payload = 101
        }));

        Assert.AreEqual("Manual 30%", rig.Unit.ControlState);
        Assert.HasCount(telemetryBefore, rig.Telemetry.ToArray());
        Assert.IsTrue(ContainsMessage(error, "result handler failed"));
    }

    private static bool ContainsMessage(Exception error, string text) =>
        error.Message.Contains(text)
        || (error is AggregateException aggregate && aggregate.InnerExceptions.Any(inner => ContainsMessage(inner, text)))
        || (error.InnerException != null && ContainsMessage(error.InnerException, text));

    [TestMethod]
    public void BeforeFirstPoll_CommandsAreRejectedAndNothingChanges()
    {
        var rig = new Rig(ready: false);

        var speed = rig.Send("SetSpeed", 45);
        var mode = rig.Send("SetMode", "Manual");

        Assert.IsFalse(speed.Accepted);
        Assert.IsFalse(mode.Accepted);
        StringAssert.Contains(speed.Reason, "not reported a valid fan reading");
        Assert.AreEqual("Manual 30%", rig.Unit.ControlState);
        Assert.IsEmpty(rig.Telemetry);
    }

    [TestMethod]
    public void BeforeFirstPoll_AirQualityIsRemembered()
    {
        var rig = new Rig(ready: false);
        rig.Air(1500);
        Assert.IsFalse(rig.Send("SetMode", "Automatic").Accepted);

        rig.Fan(FanOnline(90));

        Assert.IsTrue(rig.Send("SetMode", "Automatic").Accepted);
        Assert.AreEqual("Automatic 80%", rig.Unit.ControlState);
    }

    [TestMethod]
    public void FirstSampleOffline_CommandsRejectedAsOffline()
    {
        var rig = new Rig(ready: false);

        rig.Fan(FanDown(OperatingStatus.Offline));

        var result = rig.Send("SetSpeed", 45);
        Assert.IsFalse(result.Accepted);
        StringAssert.Contains(result.Reason, "Offline");
    }

    [TestMethod]
    public void FirstValidSample_ThenAcceptedCommandAlwaysPublishesTelemetry()
    {
        var rig = new Rig(ready: false);
        rig.Fan(FanOnline(75, second: 2));
        rig.Published.Clear();

        var result = rig.Send("SetSpeed", 45);

        Assert.IsTrue(result.Accepted);
        Assert.HasCount(1, rig.Telemetry.ToList());
        Assert.AreEqual(75, rig.Telemetry.Single().Value);
        Assert.AreEqual("Manual 45%", rig.Telemetry.Single().ControlState);
    }

    [TestMethod]
    public void RejectedCommand_PublishesResultOnly()
    {
        var rig = new Rig();

        rig.Send("SetSpeed", 101);

        Assert.HasCount(1, rig.Published);
        Assert.IsInstanceOfType<CommandResult>(rig.Published.ElementAt(0));
    }

    [TestMethod]
    [DataRow(20.0, LocalAlarmState.Normal)]
    [DataRow(19.0, LocalAlarmState.Alarm)]
    [DataRow(0.0, LocalAlarmState.Alarm)]
    [DataRow(100.0, LocalAlarmState.Normal)]
    public void Poll_FanHealthAlarmBoundary(double health, LocalAlarmState expected)
    {
        var rig = new Rig();

        rig.Fan(FanOnline(health));

        Assert.AreEqual(expected, rig.Telemetry.Last().LocalAlarmState);
        Assert.AreEqual(expected, rig.Unit.LocalAlarmState);
    }

    [TestMethod]
    public void Poll_PublishesAgreedFields()
    {
        var rig = new Rig();
        rig.Send("SetSpeed", 45);

        rig.Fan(FanOnline(75, second: 4));

        var message = rig.Telemetry.Last();
        Assert.AreEqual("VentilationUnit", message.Source);
        Assert.AreEqual("VentilationUnit", message.DeviceId);
        Assert.AreEqual(75, message.Value);
        Assert.AreEqual("%", message.Unit);
        Assert.AreEqual(OperatingStatus.Online, message.OperatingStatus);
        Assert.AreEqual("Manual 45%", message.ControlState);
        Assert.AreEqual(Start.AddSeconds(4), message.TimestampUtc);
    }

    [TestMethod]
    [DataRow(OperatingStatus.Offline)]
    [DataRow(OperatingStatus.Fault)]
    public void FanOfflineOrFault_UnknownAlarmAndEveryRequestRejected(OperatingStatus status)
    {
        var rig = new Rig();
        rig.Air(500);
        rig.Fan(FanDown(status));

        Assert.AreEqual(LocalAlarmState.Unknown, rig.Unit.LocalAlarmState);
        Assert.IsFalse(rig.Send("SetSpeed", 45).Accepted);
        Assert.IsFalse(rig.Send("SetMode", "Automatic").Accepted);
        Assert.AreEqual("Manual 30%", rig.Unit.ControlState);
    }

    [TestMethod]
    public void FanRecovers_RequestsWorkAgain()
    {
        var rig = new Rig();
        rig.Fan(FanDown(OperatingStatus.Fault));
        Assert.IsFalse(rig.Send("SetSpeed", 45).Accepted);

        rig.Fan(FanOnline(90));

        Assert.IsTrue(rig.Send("SetSpeed", 45).Accepted);
        Assert.AreEqual(LocalAlarmState.Normal, rig.Unit.LocalAlarmState);
    }

    [TestMethod]
    public void Poll_FanValidThenFault_KeepsLastValidReadingAndTime()
    {
        var rig = new Rig();

        rig.Fan(FanOnline(60, second: 1));
        rig.Fan(FanDown(OperatingStatus.Fault, second: 2));

        Assert.AreEqual(60, rig.Unit.LastValidValue);
        Assert.AreEqual(Start.AddSeconds(1), rig.Unit.LastValidTimestampUtc);
        Assert.IsNull(rig.Telemetry.Last().Value);
    }

    [TestMethod]
    [DataRow(101.0)]
    [DataRow(-1.0)]
    [DataRow(double.NaN)]
    public void Poll_OnlineFanHealthOutOfRange_TreatedAsFault(double value)
    {
        var rig = new Rig();

        rig.Fan(FanOnline(value));

        Assert.AreEqual(OperatingStatus.Fault, rig.Telemetry.Last().OperatingStatus);
        Assert.AreEqual(LocalAlarmState.Unknown, rig.Unit.LocalAlarmState);
        Assert.IsFalse(rig.Send("SetSpeed", 45).Accepted);
    }

    [TestMethod]
    public void NextFanRow_DoesNotChangeModeOrSpeed()
    {
        var rig = AutomaticAt(1500);

        rig.Fan(FanOnline(100));
        rig.Fan(FanOnline(19));
        rig.Fan(FanOnline(100));

        Assert.AreEqual("Automatic 80%", rig.Unit.ControlState);
    }

    [TestMethod]
    public void FanOfflineWhileAutomatic_StillFollowsAirQualityWhenBackOnline()
    {
        var rig = AutomaticAt(1500);
        rig.Fan(FanDown(OperatingStatus.Fault));
        rig.Air(500);
        rig.Fan(FanOnline(90));

        Assert.AreEqual("Automatic 30%", rig.Unit.ControlState);
    }

    [TestMethod]
    public void Dispose_StopsCommandsAndAirQualityReachingTheUnit()
    {
        var rig = AutomaticAt(1500);
        rig.Unit.Dispose();
        int before = rig.Published.Count;

        rig.Bus.Publish(new ControlCommand
        {
            Source = "SCADAController",
            DeviceId = "VentilationUnit",
            CommandId = Guid.NewGuid(),
            Action = "SetMode",
            Payload = "Manual"
        });
        rig.Air(500);

        Assert.HasCount(before, rig.Published);
        Assert.AreEqual("Automatic 80%", rig.Unit.ControlState);
    }

    [TestMethod]
    public void Constructor_NullDependencies_Throw()
    {
        Assert.Throws<ArgumentNullException>(() => new VentilationUnit(null!, new MessageBus()));
        Assert.Throws<ArgumentNullException>(() => new VentilationUnit(new FakeInput(), null!));
    }

    [TestMethod]
    public void Poll_ReadsOnlyItsOwnDevice()
    {
        var rig = new Rig(ready: false);

        rig.Fan(FanOnline(90));

        CollectionAssert.AreEqual(new[] { "VentilationUnit" }, rig.Input.Requested);
    }

    [TestMethod]
    public void CommandsAndAirQuality_FromSeveralThreads_KeepStateConsistent()
    {
        var rig = AutomaticAt(500);
        rig.Published.Clear();

        Parallel.Invoke(
            () =>
            {
                for (int i = 0; i < 300; i++)
                {
                    rig.Air(i % 2 == 0 ? 1500 : 500);
                }
            },
            () =>
            {
                for (int i = 0; i < 300; i++)
                {
                    rig.Bus.Publish(new ControlCommand
                    {
                        Source = "SCADAController",
                        DeviceId = "VentilationUnit",
                        CommandId = Guid.NewGuid(),
                        Action = "SetSpeed",
                        Payload = 50
                    });
                }
            });

        Assert.HasCount(300, rig.Results.ToArray());
        Assert.IsTrue(rig.Results.All(result => !result.Accepted));

        // Automatic mode never accepts SetSpeed, so the speed must still be 30 or 80.
        Assert.IsTrue(rig.Unit.ControlState is "Automatic 30%" or "Automatic 80%", rig.Unit.ControlState);
    }

    [TestMethod]
    public void Strategies_ChooseSpeedAsDesigned()
    {
        var manual = new ManualVentilationStrategy();
        var automatic = new AutomaticVentilationStrategy();

        Assert.AreEqual(45, manual.SelectSpeed(45, 5000));
        Assert.AreEqual(30, automatic.SelectSpeed(80, 1000));
        Assert.AreEqual(80, automatic.SelectSpeed(30, 1000.5));
        Assert.AreEqual(80, automatic.SelectSpeed(80, null));
        Assert.IsFalse(manual.NeedsAirQuality);
        Assert.IsTrue(automatic.NeedsAirQuality);
    }

    private sealed class FakeInput : IInputSource
    {
        private readonly Queue<InputSample> _samples = new();

        public List<string> Requested { get; } = new();

        public void Add(InputSample sample) => _samples.Enqueue(sample);

        public InputSample ReadNext(string deviceId)
        {
            Requested.Add(deviceId);
            return _samples.Dequeue();
        }

        public void Reset() { }

        public void Dispose() { }
    }
}
