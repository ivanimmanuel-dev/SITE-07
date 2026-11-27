# DataLogger

Create DataLogger with the application's shared bus and a message store before devices begin publishing:

```csharp
var logger = new DataLogger(bus, new SqliteMessageStore());
if (!await logger.FlushAsync())
    throw new IOException(logger.Error);

var controller = new SCADAController(bus, devices, logger);
```

`SqliteMessageStore` defaults to `%LOCALAPPDATA%/FiveStack/SITE-07/activity.db`. Pass an explicit path to its constructor for an isolated test database.

## Message records

| Column | Stored value |
|---|---|
| MessageId | Original GUID, used as the primary key |
| TimestampUtc | Original UTC timestamp |
| Source | Publishing module |
| DeviceId | Associated device, nullable |
| MessageType | Telemetry, Command, Result or AlarmEvent |
| PayloadJson | Complete concrete message serialized as JSON |

## Writes and status

The bus handlers capture metadata and complete concrete-type JSON, then queue the snapshots. One background worker owns SQLite access. Named SQL parameters store message contents literally, and the MessageId primary key prevents duplicate rows.

`CanOperate` is true after initialization and successful writes. `StatusChanged` reports readiness, the error, pending count and closure from the worker thread. A WPF listener dispatches presentation updates to its UI thread. A callback failure is available in `LastNotificationError`; it does not stop storage.

Microsoft.Data.Sqlite executes its asynchronous ADO methods synchronously. The dedicated worker keeps database I/O off the publishing and UI threads. See Microsoft's [asynchronous limitations](https://learn.microsoft.com/dotnet/standard/data/sqlite/async) and [SQL parameters](https://learn.microsoft.com/dotnet/standard/data/sqlite/parameters).

DataLoggerReceiver captures messages at receipt and provides a synchronized queue. `GetPendingMessages()` returns a snapshot of that queue. Disposing the receiver unsubscribes; DataLogger removes an item only after its write succeeds.

## Recover after a failure

A failed initialization or write leaves the failed message and subsequent messages queued. Pass the logger to SCADAController as its `ILoggingGuard` so new polls stop and new commands return a rejection without reaching a device.

Restore storage, then call `await logger.RetryAsync()`. The application can resume once the queue has drained. `FlushAsync()` waits for queued writes but does not retry an existing fault.

Pending messages live in memory until saved. Force-closing the process or losing power can discard them.

## Close without losing queued messages

Stop message producers and wait for the current poll before calling `await logger.TryCloseAsync()`.

- A true result means writes finished and reception closed.
- A false result leaves the logger available for storage repair and retry.

`DisposeAsync()` also rejects disposal while unsaved messages remain. After a successful close, release the controller, devices, AlarmManager, input reader and bus.

## Application integration

Both entry points enable logging. `PrototypeHost` creates the terminal backend; menu option 16 displays status and option 15 retries storage. Exit waits for pending writes.

The WPF entry point constructs the logger before the devices and passes it to SCADAController. A logging fault holds scanning, shows its cause and offers Retry logging. Closing waits for reader work and queued writes; a failed close leaves the window open for retry.

## Tests

```powershell
dotnet test FiveStack.slnx -c Release --filter "FullyQualifiedName~DataLogger|FullyQualifiedName~LoggerIntegrationTests"
```

Tests cover the receiver snapshots, temporary SQLite files, persistence after reopening, duplicates, SQL parameters, a real database lock, initialization failure, blocked close and recovery. The host integration checks all nine device sources and all four message types.

See the [test plan](../testing/data-logger-tests.md) and [recorded results](../testing/data-logger-results.md).

SRS references: REQ-FUN-019–023; REQ-INT-005; REQ-NFR-006, 009.
