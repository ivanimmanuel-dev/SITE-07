# DataLogger test plan

## Run the checks

Use Windows and the .NET 10 SDK, from the repository root:

```powershell
dotnet test FiveStack.slnx -c Release
dotnet test FiveStack.slnx -c Release --filter "FullyQualifiedName~DataLogger|FullyQualifiedName~LoggerIntegrationTests"
```

Tests create temporary SQLite databases. Run the complete suite with a single MSTest worker when investigating contention on a busy machine:

```powershell
dotnet test FiveStack.slnx -c Release --settings docs/testing/single-worker.runsettings
```

GitHub CI uses the normal parallel configuration. Store temporary output in the ignored `TestResults` folder. The [result summary](data-logger-results.md) records the earlier executions.

## Automated coverage

| Case | Check | Expected result |
|---|---|---|
| DL-01 | Publish 10 telemetry, 2 commands, 2 results and 2 alarm events | All 16 unique IDs, original metadata and complete JSON saved |
| DL-02 | Close and reopen the same database | Original records remain unchanged |
| DL-03 | Replay an existing ID with an altered payload | Existing row kept; no duplicate or overwrite |
| DL-04 | Use source text containing quotes and SQL | Text stored literally; table remains intact |
| DL-05 | Block directory creation or hold a real SQLite write lock | Logging faults; messages remain queued and close is refused |
| DL-06 | Restore storage and retry | Queue saved before operation resumes |
| DL-07 | Poll or command through the guarded controller during a fault | No new sample consumed; command rejected before device delivery |
| DL-08 | Deliberately block a worker write | Publish returns while the queue remains unsaved; retry waits for the backlog |
| DL-09 | Publish from 100 concurrent producers | Every distinct ID saved through serialized access |
| DL-10 | Throw from a status callback | Writes continue; callback error remains inspectable |
| DL-11 | Mutate a payload after Publish | Stored snapshot keeps the received contents |

`DataLoggerReceiverTests` covers reception and snapshots. `SqliteDataLoggerTests` and `DataLoggerAcceptanceTests` cover storage and recovery. `LoggerIntegrationTests` connects the logger to the nine-device host.

## Manual console checks

Use the built WPF console and a SQLite viewer. Record the build commit, expected result, actual result and pass/fail for each check.

1. Scan, issue a device command, then close. Reopen SQLite and inspect telemetry, command, result and alarm records from that session.
2. Hold an uncommitted write transaction from a second SQLite connection. Scan again and wait for the logging fault.
3. Check that scanning pauses, an attempted device action is rejected and closing leaves the window open with unsaved messages.
4. Roll back the external transaction. Select Retry logging and check that the queued messages save before scanning resumes.
5. Close, reopen the database and verify the saved IDs and payloads.

The queue lives in memory until written; use normal close/retry during these checks.
