# T45 — DataLogger message receiver

Construct `DataLoggerReceiver` with the application's existing `IMessageBus` before
polling. It subscribes to TelemetryRecord, ControlCommand, CommandResult and
AlarmEvent. `GetPendingMessages()` returns immutable snapshots containing original
metadata and full concrete-type JSON. Mutable command payloads are serialized at
receipt, not deferred until storage. Queue access is synchronized.

This task covers reception only. T53 adds the serialized SQLite worker and removes
queue entries only after successful writes. Receiver disposal unsubscribes but
does not claim messages have been saved. No device or UI behavior is changed.

Run `dotnet test FiveStack.slnx --filter FullyQualifiedName~DataLoggerReceiverTests`.
Tests cover all four types, metadata/full payload, mutable-payload snapshots,
concurrent delivery and unsubscribe. T17 and the shared message/bus contracts are
already implemented; no new teammate work is required for this task.
