using System.Globalization;
using FiveStack.Logging;
using FiveStack.Messaging;
using Microsoft.Data.Sqlite;

namespace FiveStack.Tests;

[TestClass]
[DoNotParallelize]
public sealed class SqliteDataLoggerTests
{
    [TestMethod]
    public async Task SavesMetadataAndOriginalPayloadAcrossReopenWithoutDuplicateOverwrite()
    {
        using var folder = new LogTestFolder();
        using var bus = new MessageBus();
        var message = new ControlCommand
        {
            Source = "operator'; DROP TABLE Messages;--", DeviceId = "VentilationUnit",
            TimestampUtc = new DateTime(2026, 11, 19, 12, 0, 0, DateTimeKind.Utc),
            CommandId = Guid.NewGuid(), Action = "SetSpeed", Payload = 30
        };
        await using (var logger = new DataLogger(bus, new SqliteMessageStore(folder.Database)))
        {
            Assert.IsTrue(await logger.FlushAsync());
            bus.Publish(message);
            Assert.IsTrue(await logger.FlushAsync());
            bus.Publish(message with { Payload = 80 });
            Assert.IsTrue(await logger.FlushAsync());
            Assert.AreEqual(0, logger.PendingCount);
        }
        using var connection = folder.Open();
        using var command = connection.CreateCommand();
        command.CommandText = "SELECT MessageId, TimestampUtc, Source, DeviceId, MessageType, PayloadJson FROM Messages";
        using var reader = command.ExecuteReader();
        Assert.IsTrue(reader.Read());
        Assert.AreEqual(message.MessageId.ToString("D"), reader.GetString(0));
        Assert.AreEqual(message.TimestampUtc.ToString("O", CultureInfo.InvariantCulture), reader.GetString(1));
        Assert.AreEqual(message.Source, reader.GetString(2));
        Assert.AreEqual(message.DeviceId, reader.GetString(3));
        Assert.AreEqual("Command", reader.GetString(4));
        using var json = System.Text.Json.JsonDocument.Parse(reader.GetString(5));
        Assert.AreEqual(30, json.RootElement.GetProperty("Payload").GetInt32());
        Assert.IsFalse(reader.Read());
    }

    [TestMethod]
    public async Task InitializationFailureRetainsMessagesBlocksCloseAndRecoversOnExplicitRetry()
    {
        using var folder = new LogTestFolder();
        var blockedDirectory = Path.Combine(folder.Path, "blocked");
        File.WriteAllText(blockedDirectory, "This file deliberately blocks directory creation.");
        using var bus = new MessageBus();
        await using var logger = new DataLogger(bus, new SqliteMessageStore(System.IO.Path.Combine(blockedDirectory, "activity.db")));
        Assert.IsFalse(await logger.FlushAsync());
        bus.Publish(new CommandResult { Source = "Test", CommandId = Guid.NewGuid(), Action = "Arm", Accepted = true });
        Assert.IsFalse(await logger.FlushAsync());
        Assert.IsFalse(logger.CanOperate);
        Assert.AreEqual(1, logger.PendingCount);
        Assert.IsFalse(await logger.TryCloseAsync());
        Assert.IsNotNull(logger.Error);
        File.Delete(blockedDirectory);
        Assert.IsTrue(await logger.RetryAsync());
        Assert.IsTrue(logger.CanOperate);
        Assert.AreEqual(0, logger.PendingCount);
        Assert.IsTrue(await logger.TryCloseAsync());
    }

    [TestMethod]
    public async Task RealDatabaseLockRetainsFailedWriteUntilStorageIsAvailable()
    {
        using var folder = new LogTestFolder();
        using var bus = new MessageBus();
        await using var logger = new DataLogger(bus, new SqliteMessageStore(folder.Database));
        Assert.IsTrue(await logger.FlushAsync());
        using var connection = folder.Open();
        using (var transaction = connection.BeginTransaction())
        {
            using var lockCommand = connection.CreateCommand();
            lockCommand.Transaction = transaction;
            lockCommand.CommandText = "INSERT INTO Messages VALUES ('lock','time','test',NULL,'test','{}')";
            lockCommand.ExecuteNonQuery();
            bus.Publish(new CommandResult { Source = "Test", CommandId = Guid.NewGuid(), Action = "Arm", Accepted = true });
            Assert.IsFalse(await logger.FlushAsync());
            Assert.AreEqual(1, logger.PendingCount);
            Assert.IsFalse(await logger.TryCloseAsync());
            transaction.Rollback();
        }
        Assert.IsTrue(await logger.RetryAsync());
        Assert.AreEqual(0, logger.PendingCount);
        using var count = connection.CreateCommand();
        count.CommandText = "SELECT count(*) FROM Messages";
        Assert.AreEqual(1L, count.ExecuteScalar());
    }

    internal sealed class LogTestFolder : IDisposable
    {
        public string Path { get; } = System.IO.Path.Combine(System.IO.Path.GetTempPath(), "FiveStack-Logging-" + Guid.NewGuid().ToString("N"));
        public string Database => System.IO.Path.Combine(Path, "activity.db");
        public LogTestFolder() => Directory.CreateDirectory(Path);
        public SqliteConnection Open()
        {
            var connection = new SqliteConnection(new SqliteConnectionStringBuilder { DataSource = Database, Pooling = false, DefaultTimeout = 1 }.ToString());
            connection.Open();
            return connection;
        }
        public void Dispose() => Directory.Delete(Path, true);
    }
}
