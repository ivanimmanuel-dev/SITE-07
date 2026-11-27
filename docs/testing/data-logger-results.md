# DataLogger results: November 19, 2026

Environment: Windows, .NET SDK 10.0.403, Release configuration.

| Tested work | Code | Scope | Result |
|---|---|---|---|
| Message receiver | `0016288` | Full solution suite | 341 passed, 0 failed, 0 skipped |
| SQLite persistence | `e846fb6` | Full solution suite | 344 passed, 0 failed, 0 skipped |
| Acceptance tests | `ceeedf7` with one MSTest worker | Full solution suite | 349 passed, 0 failed, 0 skipped |
| Combined logger tests | `ceeedf7` | DataLogger filter | 11 passed, 0 failed |

The persistence build built with zero errors and warnings. The recorded package audit found no known vulnerable packages with Microsoft.Data.Sqlite 10.0.15 and SQLitePCLRaw.bundle_e_sqlite3 3.0.5.

## Full-suite command

The single-worker settings file is now named `single-worker.runsettings`. To repeat that configuration:

```powershell
dotnet test FiveStack.slnx -c Release --no-build --settings docs/testing/single-worker.runsettings --logger "trx;LogFileName=logger-single-worker.trx" --results-directory TestResults
```

## Timing observations

Parallel full-suite runs on the busy test machine hit the existing MessageBus 100 ms cycle limit and one five-second shutdown wait. Logger tests passed. SQLite-lock and slow-writer test classes use `DoNotParallelize`.

A later parallel run recorded a 117 ms maximum-cycle outlier. The complete suite was then run with one worker, producing the 349-pass result above. Timing thresholds and production bus code were unchanged.

## Coverage

The recorded checks covered the 16-message batch after reopening, metadata and full payloads, duplicate preservation, SQL parameters, actual SQLite locking, initialization failure, queued-write retention, blocked close, retry, controller pause/resume, concurrent producers and callback failures.

This run covered database and backend behavior. WPF interactions and usability timings require separate execution records. See the current [manual console checks](data-logger-tests.md#manual-console-checks) when verifying a new build.
