# DataLogger

DataLogger records every received telemetry, command, result and alarm event in SQLite. It subscribes to the shared MessageBus before polling starts, snapshots each message on receipt and queues it for one background writer.

## Storage

`SqliteMessageStore` creates the database directory and Messages table when needed. The default database is `%LOCALAPPDATA%/FiveStack/SITE-07/activity.db`; tests can supply an isolated path.

| Column | Stored value |
|---|---|
| MessageId | Original GUID, used as the primary key |
| TimestampUtc | Original UTC timestamp |
| Source | Publishing module |
| DeviceId | Associated device, nullable |
| MessageType | Telemetry, Command, Result or AlarmEvent |
| PayloadJson | Complete concrete message serialized as JSON |

SQL values use named parameters. An existing MessageId keeps its original row, so retrying a write does not duplicate or overwrite it. Records remain available after the application restarts.

## Reception and writes

`DataLoggerReceiver` subscribes to all four concrete message types and captures an immutable `ReceivedMessage`. Mutable command payloads are serialized at receipt. The queue removes a message only after the store writes it successfully.

`DataLogger` owns the worker and calls the store through `IMessageStore`. SQLite work runs on that worker, outside the WPF UI thread and the bus delivery handler.

## Failure and recovery

A failed initialization or write sets `Error` and makes `CanOperate` false. The failed message and later messages stay queued. SCADAController uses `ILoggingGuard` to stop new polls and reject new device actions; a cycle already in progress can finish.

After storage is restored, `RetryAsync()` initializes the store and attempts the queued writes. Operation resumes after all pending messages have been saved. `FlushAsync()` waits for queued writes but does not retry an existing fault.

`StatusChanged` reports readiness, error, pending count and closure directly to the application. It runs on the worker thread, so the WPF listener dispatches to its UI thread. Status is not published onto the logged bus, avoiding a logging loop.

## Shutdown

Stop the poll and command producers before calling `TryCloseAsync()`. A successful close saves the queue and releases reception. A false result leaves reception and retry available; the window stays open so the operator can restore storage and retry.

`DisposeAsync()` refuses to discard unsaved messages. The queue is held in memory, so force-closing the process loses messages that have not reached SQLite.

## Validation

The [logger test plan](../testing/data-logger-tests.md) covers the known 16-message batch, persistence, duplicate handling, SQL parameters, actual write-lock failures, blocked close, retry and concurrent producers. Recorded executions are in [logger results](../testing/data-logger-results.md).

For integration code, see [DataLogger usage](../implementation/data-logger.md) and [message reception](../implementation/data-logger-receiver.md).

SRS references: REQ-FUN-019–023; REQ-INT-005; REQ-NFR-006, 009.
