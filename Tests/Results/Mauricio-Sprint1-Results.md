# Sprint 1 test results — Mauricio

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

## Review follow-up

Four added tests passed:
- Generator telemetry is published when a result subscriber throws.
- Lighting telemetry is published when a result subscriber throws.
- PollOnce continues polling other devices when one device fails.
- SendCommand delivers the command and reports subscriber failures.

The raw TRX file was replaced with this summary to exclude local
filesystem paths and machine identifiers.

## Scope

These results cover component and integration tests.
Full WPF dashboard, SQLite and application lifecycle verification
remain pending.