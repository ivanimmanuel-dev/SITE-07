# T53 — SQLite DataLogger

Depends only on T45 and existing shared code. No WPF changes are included.

```csharp
var logger = new DataLogger(bus, new SqliteMessageStore());
if (!await logger.FlushAsync())
    throw new IOException(logger.Error); // report startup failure; do not begin polling
var controller = new SCADAController(bus, devices, logger);
```

The default database is under LocalApplicationData/FiveStack/SITE-07/activity.db.
An explicit path can be supplied for tests or a writable deployment location.
One background worker owns all SQLite calls. Bus handlers only snapshot and queue
messages, so SQLite I/O does not execute on the publishing/UI thread. All six
Messages columns match the design; payload JSON includes concrete-type fields.
Named SQL parameters protect source, identifiers and payload text. MessageId is
the primary key; retrying it does not change the existing record.

On initialization/write failure, the unsaved head and later messages remain in
memory. `CanOperate` becomes false; the opt-in controller guard pauses new polling
cycles and rejects new commands without delivering them to devices. The current
cycle may finish. `StatusChanged` is an out-of-band worker-thread callback; WPF
consumers must dispatch to their UI thread. Observer exceptions are available as
`LastNotificationError`, and logging status is never published onto the logged bus.

Restore storage and `await logger.RetryAsync()`. Operation resumes only after the
pending queue drains successfully. `FlushAsync()` waits for current queued writes
but does not silently retry a fault. New messages received during a fault remain
queued. In-memory pending records cannot survive process termination or power loss.

Stop the polling/command producers before shutdown. `await logger.TryCloseAsync()`
returns false if failed writes remain, leaving subscriptions and retry alive.
`DisposeAsync()` also refuses to discard pending data. After a successful close,
dispose devices, input and bus. The application must keep its window open after a
false close result and expose Retry logging; this WPF wiring is separate work.

Tests: `dotnet test FiveStack.slnx --filter FullyQualifiedName~SqliteDataLoggerTests`.
They use actual temporary SQLite files, test reopen/duplicate preservation and SQL
parameter handling, provoke initialization failure and an actual database lock,
and verify retained writes, blocked close and recovery.

Implementation notes: Microsoft.Data.Sqlite's async ADO methods execute synchronously,
so this implementation uses a dedicated Task worker, not async-named database APIs.
See https://learn.microsoft.com/dotnet/standard/data/sqlite/async and
https://learn.microsoft.com/dotnet/standard/data/sqlite/parameters.


## Application integration

The console starts PrototypeHost with logging enabled. Option 16 shows logger
readiness and pending messages. Option 15 retries storage. Exit waits for pending
messages and stays in the console when storage cannot save them.

WPF creates the logger before the devices and passes it to SCADAController.
The dashboard shows SQLite status and offers Retry logging. Closing stops the
simulation, waits for reader work, and drains the logger before releasing the
controller, devices, input and bus. If writes fail, the window stays open for retry.

The database defaults to %LOCALAPPDATA%/FiveStack/SITE-07/activity.db.
PrototypeHost accepts an explicit databasePath for isolated integration checks.
Its existing default keeps logging disabled for callers that only need device
simulation. Both application entry points enable logging.

Run LoggerIntegrationTests to verify all nine device sources and all four message
types are saved through the host, and that startup storage failure blocks polling
until retry succeeds. WPF still displays LabDoor and TemperatureSensor.
