# Controller, generator and lighting test results

- Date: November 27, 2026.
- Application source: `d631609`.
- Environment: Windows, .NET SDK 11.0.100, Release configuration targeting .NET 10.
- Full suite: 351 passed, 0 failed, 0 skipped.

```powershell
dotnet test FiveStack.slnx -c Release
```

## Component results

| Test class | Passed cases |
|---|---|
| BackupGeneratorTests | 18 |
| EmergencyLightingTests | 18 |
| SCADAControllerTests | 9 |
| DeviceCsvIntegrationTests | 3 |
| FailureHandlingTests | 4 |
| Total | 52 |

The cases cover fuel and battery boundaries, command validation and target isolation, initial settings, CSV replay and recovery, registration, polling and disposal.

The four subscriber-failure cases verify that generator and lighting telemetry is still published when a result subscriber throws, PollOnce attempts other devices after a failure, and SendCommand reports delivery failures after attempting the command.

See [application checks](application-checks-2026-11-27.md) for the WPF and SQLite results and the command used to save the full-suite TRX.
