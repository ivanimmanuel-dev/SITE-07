# Alarm test results

- Date: November 9, 2026.
- Environment: Windows, .NET SDK 10.0.401.
- Command: `dotnet test FiveStack.slnx --configuration Release`.
- Result: 319 passed, 0 failed, 0 skipped.
- Added alarm cases: 38, all passed.

The alarm cases cover signal health, command correlation and rejection, acknowledgement, all reset gates, clear-before-acknowledgement, recurring conditions, separate input faults, snapshot isolation, subscription disposal, concurrent updates and throwing event/result/telemetry subscribers. The integration case runs all nine real device classes through the CSV reader, shared bus and controller, then acknowledges, clears and resets a temperature alarm.

For host and HMI results, see [application checks](application-checks-2026-11-27.md).
