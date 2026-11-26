# Receiving messages for logging

Construct `DataLoggerReceiver` with the shared `IMessageBus` before polling. It subscribes to TelemetryRecord, ControlCommand, CommandResult and AlarmEvent.

Each received message becomes an immutable `ReceivedMessage` snapshot with its original metadata and full concrete-type JSON. Serialization happens at receipt, so later changes to a mutable command payload do not alter the snapshot. Queue access is synchronized.

`GetPendingMessages()` returns a snapshot of the queue. DataLogger's worker removes a queued item only after the store writes that item successfully. Disposing the receiver unsubscribes; saving and retrying belong to [DataLogger](data-logger.md).

## Tests

```powershell
dotnet test FiveStack.slnx -c Release --filter "FullyQualifiedName~DataLoggerReceiverTests"
```

Coverage includes all four message types, metadata and complete payloads, mutable-payload capture, concurrent delivery and unsubscribe.
