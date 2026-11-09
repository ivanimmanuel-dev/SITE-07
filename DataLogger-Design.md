# T17 — DataLogger Research and Design

**Project:** FiveStack — SITE-07  
**Task:** T17 — DataLogger Research and Design  
**Status:** Draft — pending T03 and T04 interface review

## 1. Test Cases

The following test cases define the expected behaviour of DataLogger.

| Test ID | Test Scenario | Input / Condition | Expected Result |
|---|---|---|---|
| DL-01 | Store received messages | 10 telemetry, 2 commands, 2 results, 2 alarm events | All 16 messages saved exactly once. |
| DL-02 | Database persistence | Restart application | Previously stored records remain available. |
| DL-03 | Duplicate prevention | Retry existing MessageId | No duplicate record is created. |
| DL-04 | Database write failure | SQLite write fails | Logging fault reported; polling and new commands paused; pending messages retained. |
| DL-05 | Logging recovery | Storage restored and Retry logging selected | Pending messages saved once before operation resumes. |
| DL-06 | Shutdown with pending writes | Attempt to close while messages remain unsaved | Application remains open and reports logging fault. |
| DL-07 | Message integrity | Inspect saved message | Original metadata and complete JSON payload preserved. |

## 2. SQLite Storage and Write-Failure Behaviour

### Message Storage

DataLogger subscribes to the shared MessageBus before simulation starts and stores these message types:

- TelemetryRecord
- ControlCommand
- CommandResult
- AlarmEvent

### SQLite Messages Table

| Column | Description |
|---|---|
| MessageId | Unique message GUID (primary key). |
| TimestampUtc | Original UTC timestamp. |
| Source | Module publishing the message. |
| DeviceId | Associated device ID, nullable. |
| MessageType | Message category. |
| PayloadJson | Complete serialized JSON payload. |

### Write-Failure Behaviour

- Create the SQLite database and Messages table if absent.
- Preserve stored messages across application restarts.
- Use parameterized SQL and prevent duplicate MessageId entries.
- Report a logging fault when a database write fails.
- Pause polling and block new control commands during a logging fault.
- Retain unsaved messages in memory until retry succeeds.
- Resume normal operation only after all pending messages are saved.
- Prevent shutdown while pending messages remain unsaved.
- Perform database writes outside the WPF UI thread.

## 3. Inputs, Outputs and DataLogger Interface

### Inputs

| Input | Description |
|---|---|
| MessageBus messages | Incoming telemetry, commands, results and alarm events. |
| Database configuration | SQLite storage location and connection settings. |
| Retry request | Requests another attempt to save pending messages. |
| Application lifecycle | Startup and shutdown notifications. |

### Outputs

| Output | Description |
|---|---|
| SQLite records | Persisted application messages. |
| Logging status | Operational or faulted condition. |
| Write-failure report | Information about unsuccessful database writes. |
| Pending messages | Unsaved messages retained for retry. |

### DataLogger Interface

The DataLogger component will provide operations to:

- Initialize SQLite storage.
- Subscribe to MessageBus.
- Receive and save application messages.
- Report write failures and logging status.
- Retain and retry pending messages.
- Complete pending writes during shutdown.

Final C# interface signatures and shared message types will be aligned with T03 and T04.

## 4. Message-Persistence and Logging Requirements

### Message Persistence

- Every received message must be saved exactly once.
- Records must preserve their original timestamps, source, device ID, message type and complete JSON payload.
- Stored messages must remain available across application restarts.
- Duplicate message IDs must not create additional records.

### Logging Recovery

- Database write failures must be reported immediately.
- Pending messages must remain available for retry.
- Polling and new commands remain paused until logging recovers.
- Successful retry must save all pending messages before normal operation resumes.

### Integration Requirements

- DataLogger receives messages through the shared MessageBus.
- SQLite operations must not block the WPF UI thread.
- DataLogger must not directly control devices.
- Database operations and message delivery must support safe application shutdown.

## Dependencies

- **T03:** Shared architecture, interfaces and message definitions.
- **T04:** MessageBus design, subscriptions and routing.

**Status:** Design draft prepared for team review. Test cases are planned, not executed.

**SRS References:** REQ-FUN-019, REQ-FUN-020, REQ-FUN-021, REQ-INT-005, REQ-NFR-006, REQ-NFR-009.

## Sprint 1 requirements review

Reviewed against the SRS on November 8, 2026. Store the full concrete message
payload, including CommandId on commands/results and lifecycle fields on alarm
events. On duplicate MessageId, retain the existing row unchanged. Subscribe to
all four concrete message types before the first polling cycle. Use a serialized
worker off the UI thread and a status callback to notify the controller of write
failure without a message-bus logging feedback loop. Keep pending messages until
all retries persist successfully; polling, new commands and close must remain
blocked during that interval. Database setup uses writable application data.
These are acceptance requirements for the Sprint 2 implementation, not claims
of executed database tests. Final shared-contract acceptance needs T03/T04 review.
