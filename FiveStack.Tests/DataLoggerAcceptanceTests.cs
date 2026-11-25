using System.Globalization;
using System.Text.Json;
using FiveStack.Controllers;
using FiveStack.Devices;
using FiveStack.Logging;
using FiveStack.Messaging;
using FiveStack.Simulation;

namespace FiveStack.Tests;

[TestClass]
[DoNotParallelize]
public sealed class DataLoggerAcceptanceTests
{
    [TestMethod]
    public async Task KnownSixteenMessageBatchRetainsEveryIdMetadataAndCompletePayloadAfterReopen()
    {
        using var folder = new SqliteDataLoggerTests.LogTestFolder();
        using var bus = new MessageBus();
        var messages = KnownBatch();
        await using (var logger = new DataLogger(bus, new SqliteMessageStore(folder.Database)))
        {
            foreach (var message in messages) bus.Publish(message);
            Assert.IsTrue(await logger.FlushAsync());
            Assert.AreEqual(0, logger.PendingCount);
        }
        // A new instance initializes the same database, preserving earlier sessions.
        await using (var reopened = new DataLogger(bus, new SqliteMessageStore(folder.Database)))
        {
            Assert.IsTrue(await reopened.FlushAsync());
            foreach (var message in messages) bus.Publish(message);
            Assert.IsTrue(await reopened.FlushAsync());
        }
        using var connection = folder.Open();
        using var command = connection.CreateCommand();
        command.CommandText = "SELECT MessageId, TimestampUtc, Source, DeviceId, MessageType, PayloadJson FROM Messages";
        using var reader = command.ExecuteReader();
        var expected = messages.ToDictionary(m => m.MessageId);
        var found = new HashSet<Guid>();
        while (reader.Read())
        {
            var id = Guid.Parse(reader.GetString(0));
            Assert.IsTrue(found.Add(id));
            var message = expected[id];
            Assert.AreEqual(message.TimestampUtc.ToString("O", CultureInfo.InvariantCulture), reader.GetString(1));
            Assert.AreEqual(message.Source, reader.GetString(2));
            Assert.AreEqual(message.DeviceId, reader.IsDBNull(3) ? null : reader.GetString(3));
            Assert.AreEqual(message.MessageType.ToString(), reader.GetString(4));
            Assert.AreEqual(JsonSerializer.Serialize(message, message.GetType()), reader.GetString(5));
        }
        Assert.HasCount(16, found);
        Assert.AreEqual(10, messages.Count(m => m is TelemetryRecord));
        Assert.AreEqual(2, messages.Count(m => m is ControlCommand));
        Assert.AreEqual(2, messages.Count(m => m is CommandResult));
        Assert.AreEqual(2, messages.Count(m => m is AlarmEvent));
    }

    [TestMethod]
    public async Task LoggingFaultPausesPollingRejectsNewActionsAndBlocksCloseUntilRetryCompletes()
    {
        using var bus = new MessageBus();
        var store = new SwitchableStore();
        await using var logger = new DataLogger(bus, store);
        Assert.IsTrue(await logger.FlushAsync());
        using var input = new ValidInput();
        using var device = new BackupGenerator(input, bus);
        using var controller = new SCADAController(bus, [device], logger);
        controller.PollOnce();
        Assert.IsTrue(await logger.FlushAsync());
        store.Fail = true;
        bus.Publish(new CommandResult { Source = "Test", CommandId = Guid.NewGuid(), Action = "Test", Accepted = false });
        Assert.IsFalse(await logger.FlushAsync());
        var previousPolls = input.Polls;
        Assert.ThrowsExactly<AggregateException>(() => controller.PollOnce());
        Assert.AreEqual(previousPolls, input.Polls);
        var commands = new List<ControlCommand>();
        var results = new List<CommandResult>();
        using var commandsSub = bus.Subscribe<ControlCommand>(commands.Add);
        using var resultsSub = bus.Subscribe<CommandResult>(results.Add);
        var id = controller.SendCommand(BackupGenerator.Id, "Start");
        Assert.IsEmpty(commands);
        Assert.HasCount(1, results);
        Assert.IsFalse(results[0].Accepted);
        Assert.AreEqual(id, results[0].CommandId);
        Assert.AreEqual("Stopped", device.ControlState);
        Assert.IsFalse(await logger.TryCloseAsync());
        Assert.AreEqual(2, logger.PendingCount);
        store.Fail = false;
        Assert.IsTrue(await logger.RetryAsync());
        Assert.AreEqual(0, logger.PendingCount);
        Assert.IsTrue(logger.CanOperate);
        controller.PollOnce();
        controller.SendCommand(BackupGenerator.Id, "Start");
        Assert.AreEqual("Running", device.ControlState);
        Assert.IsTrue(await logger.FlushAsync());
    }

    [TestMethod]
    public async Task SlowStorageDoesNotBlockPublisherAndOperationStaysPausedUntilRetryDrains()
    {
        using var bus = new MessageBus();
        using var gate = new ManualResetEventSlim(false);
        var entered = new TaskCompletionSource<bool>(TaskCreationOptions.RunContinuationsAsynchronously);
        var store = new SwitchableStore();
        await using var logger = new DataLogger(bus, store);
        Assert.IsTrue(await logger.FlushAsync());
        store.Fail = true;
        bus.Publish(KnownBatch()[0]);
        Assert.IsFalse(await logger.FlushAsync());
        store.Fail = false;
        store.BeforeWrite = () => { entered.TrySetResult(true); if (!gate.Wait(TimeSpan.FromSeconds(10))) throw new TimeoutException(); };
        var retry = logger.RetryAsync();
        try
        {
            await entered.Task.WaitAsync(TimeSpan.FromSeconds(5));
            Assert.IsFalse(logger.CanOperate);
            Assert.AreEqual(1, logger.PendingCount);
            // Publish another record while the writer is blocked: publication must still finish.
            await Task.Run(() => bus.Publish(KnownBatch()[1])).WaitAsync(TimeSpan.FromSeconds(5));
            Assert.IsFalse(retry.IsCompleted);
        }
        finally { gate.Set(); }
        Assert.IsTrue(await retry);
        Assert.AreEqual(0, logger.PendingCount);
        Assert.IsTrue(logger.CanOperate);
    }

    [TestMethod]
    public async Task ConcurrentPublishersPersistDistinctRecordsThroughOneSerializedWorker()
    {
        using var folder = new SqliteDataLoggerTests.LogTestFolder();
        using var bus = new MessageBus();
        await using var logger = new DataLogger(bus, new SqliteMessageStore(folder.Database));
        var messages = Enumerable.Range(0, 100).Select(i => new CommandResult
        {
            Source = "Concurrent", CommandId = Guid.NewGuid(), Action = "Test " + i, Accepted = true
        }).ToArray();
        Parallel.ForEach(messages, bus.Publish);
        Assert.IsTrue(await logger.FlushAsync());
        using var connection = folder.Open();
        using var command = connection.CreateCommand();
        command.CommandText = "SELECT count(DISTINCT MessageId) FROM Messages";
        Assert.AreEqual(100L, command.ExecuteScalar());
    }

    [TestMethod]
    public async Task StatusCallbackFailureDoesNotCreateLoggingMessagesOrStopWrites()
    {
        using var bus = new MessageBus();
        var store = new SwitchableStore();
        await using var logger = new DataLogger(bus, store);
        int busMessages = 0;
        using var sub = bus.Subscribe<CommandResult>(_ => Interlocked.Increment(ref busMessages));
        logger.StatusChanged += _ => throw new InvalidOperationException("UI callback failed");
        bus.Publish(new CommandResult { Source = "Test", CommandId = Guid.NewGuid(), Action = "Test", Accepted = true });
        Assert.IsTrue(await logger.FlushAsync());
        Assert.IsNotNull(logger.LastNotificationError);
        Assert.AreEqual(1, busMessages);
        Assert.HasCount(1, store.Saved);
    }

    private static Message[] KnownBatch()
    {
        var batch = new List<Message>();
        for (int i = 0; i < 10; i++)
            batch.Add(new TelemetryRecord { Source = "AirQualitySensor", DeviceId = "AirQualitySensor", Value = 900 + i, Unit = "ppm", OperatingStatus = OperatingStatus.Online, LocalAlarmState = LocalAlarmState.Normal });
        for (int i = 0; i < 2; i++)
        {
            var id = Guid.NewGuid();
            batch.Add(new ControlCommand { Source = "Controller", DeviceId = "VentilationUnit", CommandId = id, Action = "SetSpeed", Payload = 30 + i });
            batch.Add(new CommandResult { Source = "VentilationUnit", DeviceId = "VentilationUnit", CommandId = id, Action = "SetSpeed", Accepted = true, ControlState = "Manual " + (30 + i) + "%" });
            batch.Add(new AlarmEvent { Source = "AlarmManager", SourceDeviceId = "AirQualitySensor", ConditionId = "High", ConditionActive = i == 0, Acknowledged = false, Lifecycle = i == 0 ? AlarmLifecycle.Raised : AlarmLifecycle.ConditionCleared });
        }
        var time = new DateTime(2026, 11, 19, 12, 0, 0, DateTimeKind.Utc);
        return batch.Select((message, i) => message with { TimestampUtc = time.AddSeconds(i) }).ToArray();
    }

    private sealed class SwitchableStore : IMessageStore
    {
        public volatile bool Fail;
        public Action? BeforeWrite;
        public List<ReceivedMessage> Saved { get; } = new();
        public void Initialize() { }
        public void Write(ReceivedMessage message)
        {
            if (Fail) throw new IOException("Controlled storage failure");
            BeforeWrite?.Invoke();
            Saved.Add(message);
        }
        public void Dispose() { }
    }

    private sealed class ValidInput : IInputSource
    {
        public int Polls;
        public InputSample ReadNext(string deviceId)
        {
            Polls++;
            return new(deviceId, 90, "%", OperatingStatus.Online, DateTime.UtcNow);
        }
        public void Reset() { }
        public void Dispose() { }
    }
}
