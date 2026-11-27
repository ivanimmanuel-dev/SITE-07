# Controller generator and lighting test results

## Environment

- macOS ARM64
- .NET SDK 10.0.403

## Command

```powershell
dotnet test FiveStack.slnx
```

## Result

- Total: 215
- Passed: 215
- Failed: 0
- Skipped: 0
- Build succeeded with 7 MSTest analyzer warnings.

## Coverage

The suite includes 52 controller and device cases covering:

- BackupGenerator.
- EmergencyLighting.
- Initial SCADAController flow.
- CSV integration and recovery.
- Subscriber failure handling.

## Subscriber failure cases

Four subscriber-failure tests passed:

- Generator telemetry is published when a result subscriber throws.
- Lighting telemetry is published when a result subscriber throws.
- PollOnce continues polling other devices when one device fails.
- SendCommand delivers the command and reports subscriber failures.

For WPF and SQLite results, see [application checks](application-checks-2026-11-27.md).
