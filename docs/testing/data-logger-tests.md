# T60 — DataLogger test plan and integration handoff

## Build and run

Use .NET SDK 10 on Windows, from the solution root:

```text
dotnet restore FiveStack.slnx
dotnet build FiveStack.slnx --configuration Release --no-restore
dotnet test FiveStack.slnx --configuration Release --no-build
dotnet test FiveStack.slnx --configuration Release --filter FullyQualifiedName~DataLogger
```

The test suite creates isolated temporary SQLite files; no production database or
Microsoft account is needed. Explicitly blocking storage tests do not run in
parallel with timing benchmarks. Raw local reports belong in ignored TestResults;
the reviewed result summary is `data-logger-results.md`.

For a busy local machine, run the same suite and unchanged timing assertions with
one worker: `dotnet test FiveStack.slnx --configuration Release --settings docs/testing/logger.runsettings`.
The normal GitHub workflow has not been changed to use this setting.

## Automated acceptance coverage

| Case | Check | Expected outcome |
|---|---|---|
| DL-01 | Publish 10 telemetry, 2 commands, 2 results, 2 alarm events | All 16 unique IDs, original timestamps/source/device/type and full concrete JSON are stored |
| DL-02 | Close logger; create a new logger over the same database | Original records survive unchanged |
| DL-03 | Replay an existing ID, including an altered payload | One row remains; existing contents are not overwritten |
| DL-04 | Use a source containing quotes and SQL text | Text is stored literally; Messages table remains intact |
| DL-05 | Block database directory creation or hold a real SQLite write lock | Logging faults; failed and later messages remain queued; close is refused |
| DL-06 | Restore storage and request RetryAsync | Pending entries save before operation becomes available again |
| DL-07 | Attach optional logger guard to SCADAController while faulted | Polling does not read another sample; commands are rejected without delivery to the device |
| DL-08 | Block a worker write deliberately | Publish still returns; retry remains incomplete and operation paused until the backlog is saved |
| DL-09 | Publish concurrently from 100 producers | Every distinct ID is stored through serialized access |
| DL-10 | Make a status callback throw | Writes continue; callback error remains inspectable; no recursive log messages are emitted |
| DL-11 | Mutate a command payload after Publish | Stored snapshot retains the contents as received |

## Interface and ownership

T45 supplies `DataLoggerReceiver` and immutable `ReceivedMessage` snapshots.
T53 supplies `IMessageStore`, `SqliteMessageStore`, `DataLogger`, status and the
optional `ILoggingGuard`. Application code creates one bus, constructs the logger
before polling, awaits successful initialization and injects it into the
controller. Status callbacks run on the worker and must dispatch to WPF.

Stop message producers before TryCloseAsync. A false result means the application
must remain open for storage repair/retry. A successful close flushes and
unsubscribes. Never use receiver disposal as proof that records were saved.
Pending messages are in memory; forced process termination loses unsaved records.

## Work that still depends on the team

These tests use the current shared bus/controller and temporary SQLite storage.
They do not claim that the dashboard has a logging-status panel, Retry logging
button or blocked-close dialog. The UI/composition owner must wire those surfaces
to the implemented API and run manual application checks. T63 also depends on
T58 and T62 on the board; its Test Plan Sampler and full Sprint 2 rehearsal are
not marked complete here. Peer review is required before these PRs merge.

Manual handoff scenarios: fail storage while polling; verify the displayed fault,
paused controls and preserved readings; try closing and verify the window stays
open; restore storage and retry; confirm polling resumes only after pending data
is saved; reopen the database and inspect the saved IDs and payloads.
