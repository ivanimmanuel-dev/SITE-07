# Alarm test results

- Date: November 27, 2026.
- Application source: `d631609`.
- Environment: Windows, .NET SDK 11.0.100, Release configuration targeting .NET 10.
- Full suite: 351 passed, 0 failed, 0 skipped.
- AlarmFlowTests: 38 passed cases.

```powershell
dotnet test FiveStack.slnx -c Release
```

The alarm cases cover signal health, command correlation and rejection, acknowledgement, all reset gates, clear-before-acknowledgement, recurring conditions, separate input faults, snapshot isolation, subscription disposal, concurrent updates and throwing event/result/telemetry subscribers. The integration case runs all nine device classes through the CSV reader, shared bus and controller, then acknowledges, clears and resets a temperature alarm.

See [application checks](application-checks-2026-11-27.md) for the WPF results and the command used to save the full-suite TRX.
