using System.Globalization;
using Microsoft.Data.Sqlite;

namespace FiveStack.Logging;

public sealed class SqliteMessageStore : IMessageStore
{
    private SqliteConnection? _connection;
    public string DatabasePath { get; }

    public SqliteMessageStore(string? databasePath = null)
    {
        DatabasePath = Path.GetFullPath(databasePath ?? Path.Combine(
            Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),
            "FiveStack", "SITE-07", "activity.db"));
    }

    public void Initialize()
    {
        Dispose();
        Directory.CreateDirectory(Path.GetDirectoryName(DatabasePath)!);
        var connection = new SqliteConnection(new SqliteConnectionStringBuilder
        {
            DataSource = DatabasePath, Pooling = false, DefaultTimeout = 1
        }.ToString());
        try
        {
            connection.Open();
            using var command = connection.CreateCommand();
            command.CommandText = """
                CREATE TABLE IF NOT EXISTS Messages (
                    MessageId TEXT PRIMARY KEY NOT NULL,
                    TimestampUtc TEXT NOT NULL,
                    Source TEXT NOT NULL,
                    DeviceId TEXT NULL,
                    MessageType TEXT NOT NULL,
                    PayloadJson TEXT NOT NULL
                );
                """;
            command.ExecuteNonQuery();
            _connection = connection;
        }
        catch
        {
            connection.Dispose();
            throw;
        }
    }

    public void Write(ReceivedMessage message)
    {
        var connection = _connection ?? throw new InvalidOperationException("SQLite storage is not initialized.");
        using var command = connection.CreateCommand();
        command.CommandText = """
            INSERT INTO Messages (MessageId, TimestampUtc, Source, DeviceId, MessageType, PayloadJson)
            VALUES ($id, $time, $source, $device, $type, $payload)
            ON CONFLICT(MessageId) DO NOTHING;
            """;
        command.Parameters.AddWithValue("$id", message.MessageId.ToString("D"));
        command.Parameters.AddWithValue("$time", message.TimestampUtc.ToString("O", CultureInfo.InvariantCulture));
        command.Parameters.AddWithValue("$source", message.Source);
        command.Parameters.AddWithValue("$device", (object?)message.DeviceId ?? DBNull.Value);
        command.Parameters.AddWithValue("$type", message.MessageType.ToString());
        command.Parameters.AddWithValue("$payload", message.PayloadJson);
        command.ExecuteNonQuery();
    }

    public void Dispose()
    {
        _connection?.Dispose();
        _connection = null;
    }
}
