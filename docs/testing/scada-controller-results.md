# Controller generator and lighting test results

## Environment

- macOS ARM64
- .NET SDK 10.0.403

## Command

dotnet test FiveStack.slnx

## Result

- Total: 215
- Passed: 215
- Failed: 0
- Skipped: 0
- Build succeeded with 7 MSTest analyzer warnings.

## Coverage

The suite includes the existing team tests and 52 added cases for:
- BackupGenerator.
- EmergencyLighting.
- Initial SCADAController flow.
- CSV integration and recovery.
- Failure handling requested during PR review.

## Subscriber failure cases

Four subscriber-failure tests passed:
- Generator telemetry is published when a result subscriber throws.
- Lighting telemetry is published when a result subscriber throws.
- PollOnce continues polling other devices when one device fails.
- SendCommand delivers the command and reports subscriber failures.

## Scope

This recorded run covered component and CSV/controller integration tests before the full WPF console and SQLite integration. It did not exercise the current dashboard or application shutdown flow.