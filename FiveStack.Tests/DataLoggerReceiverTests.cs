using System.Text.Json;
using FiveStack.Logging;
using FiveStack.Messaging;

namespace FiveStack.Tests;

[TestClass]
public sealed class DataLoggerReceiverTests
{
    [TestMethod]
    public void ReceivesAllFourConcreteTypesWithFullContentsAndOriginalMetadata()
    {
        using var bus = new MessageBus();
        using var receiver = new DataLoggerReceiver(bus);
        var commandId = Guid.NewGuid();
        var time = new DateTime(2026, 11, 19, 12, 0, 0, DateTimeKind.Utc);
        var telemetry = new TelemetryRecord { Source = "AirQualitySensor", DeviceId = "AirQualitySensor", TimestampUtc = time, Value = 1001, Unit = "ppm", OperatingStatus = OperatingStatus.Online, LocalAlarmState = LocalAlarmState.Alarm };
        var command = new ControlCommand { Source = "Controller", DeviceId = "VentilationUnit", CommandId = commandId, Action = "SetSpeed", Payload = 80 };
        var result = new CommandResult { Source = "VentilationUnit", DeviceId = "VentilationUnit", CommandId = commandId, Action = "SetSpeed", Accepted = true, ControlState = "Manual 80%" };
        var alarm = new AlarmEvent { Source = "AlarmManager", SourceDeviceId = "AirQualitySensor", ConditionId = "High", ConditionActive = true, Acknowledged = false, Lifecycle = AlarmLifecycle.Raised };
        bus.Publish(telemetry); bus.Publish(command); bus.Publish(result); bus.Publish(alarm);
        var messages = receiver.GetPendingMessages();
        Assert.HasCount(4, messages);
        Assert.AreEqual(telemetry.MessageId, messages[0].MessageId);
        Assert.AreEqual(time, messages[0].TimestampUtc);
        Assert.AreEqual("AirQualitySensor", messages[0].Source);
        Assert.IsNull(messages[3].DeviceId);
        Assert.AreEqual(MessageType.AlarmEvent, messages[3].MessageType);
        using var t = JsonDocument.Parse(messages[0].PayloadJson);
        using var c = JsonDocument.Parse(messages[1].PayloadJson);
        using var r = JsonDocument.Parse(messages[2].PayloadJson);
        using var a = JsonDocument.Parse(messages[3].PayloadJson);
        Assert.AreEqual(1001.0, t.RootElement.GetProperty("Value").GetDouble());
        Assert.AreEqual(commandId, c.RootElement.GetProperty("CommandId").GetGuid());
        Assert.AreEqual(80, c.RootElement.GetProperty("Payload").GetInt32());
        Assert.AreEqual("Manual 80%", r.RootElement.GetProperty("ControlState").GetString());
        Assert.AreEqual("AirQualitySensor", a.RootElement.GetProperty("SourceDeviceId").GetString());
    }

    [TestMethod]
    public void CapturesMutablePayloadBeforePublisherChangesIt()
    {
        using var bus = new MessageBus();
        using var receiver = new DataLoggerReceiver(bus);
        var payload = new Dictionary<string, int> { ["Speed"] = 30 };
        bus.Publish(new ControlCommand { Source = "Test", CommandId = Guid.NewGuid(), Action = "SetSpeed", Payload = payload });
        payload["Speed"] = 80;
        using var json = JsonDocument.Parse(receiver.GetPendingMessages()[0].PayloadJson);
        Assert.AreEqual(30, json.RootElement.GetProperty("Payload").GetProperty("Speed").GetInt32());
    }

    [TestMethod]
    public void ConcurrentPublicationsAreRetainedAndDisposalStopsLaterReception()
    {
        using var bus = new MessageBus();
        using var receiver = new DataLoggerReceiver(bus);
        Parallel.For(0, 100, _ => bus.Publish(new CommandResult { Source = "Test", CommandId = Guid.NewGuid(), Action = "Arm", Accepted = true }));
        Assert.AreEqual(100, receiver.PendingCount);
        Assert.AreEqual(100, receiver.GetPendingMessages().Select(m => m.MessageId).Distinct().Count());
        receiver.Dispose();
        bus.Publish(new CommandResult { Source = "Test", CommandId = Guid.NewGuid(), Action = "Arm", Accepted = true });
        Assert.AreEqual(100, receiver.PendingCount);
    }
}
