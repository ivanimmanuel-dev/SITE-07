# T74 baseline validation

Executed December 9, 2026 on Windows using .NET SDK 10.0.403. Tested merged baseline: `e60100ab134dcec7cd873ad103ea3d85edb6bd79`. This is report preparation, not T77 signoff on a future corrected build.

| Measurement | Result |
|---|---|
| Release solution build | Passed, zero warnings and zero errors |
| MSTest suite under coverage collection | 351 passed, zero failed, zero skipped |
| FiveStack backend line coverage | 89.69% |
| FiveStack backend branch coverage | 84.90% |
| WPF functional checks | 22 passed, zero failed |

Coverage used Microsoft's dotnet-coverage 18.12.0, Cobertura output, dynamic collection over the test process and its children. The percentages above are the `FiveStack` package values (line-rate 0.896913985554826, branch-rate 0.8490338164251208), including the terminal Program.cs. The WPF application and standalone tools were not loaded by this MSTest run and are not included. The separate WPF functional run is not included in those percentages. Test-code coverage is intentionally not presented as product coverage. Overall XML root rates include test code and must not be quoted as application coverage.

The WPF functional checks exercise the real Step/Run/Hold handlers, nine rows, control feedback, suppression confirmation callback, fault display, alarm acknowledgement/reset and SQLite writes. They are automated checks, not a real visiting-tester rehearsal or a manual test of the confirmation dialog. The 4.2-second scanning check observed 38 dispatcher callbacks.

## Reproduce

Install the pinned coverage tool into a local tool folder, then from the repository root:

```powershell
dotnet tool install dotnet-coverage --version 18.12.0 --tool-path .coverage-tools
dotnet build FiveStack.slnx -c Release
.coverage-tools/dotnet-coverage collect 'dotnet test FiveStack.slnx -c Release --no-build --no-restore --settings docs/testing/single-worker.runsettings --logger trx;LogFileName=t74-tests.trx --results-directory TestResults/t74' -f cobertura -o TestResults/t74/coverage.cobertura.xml
dotnet run --project tools/WpfChecks -c Release -- functional
```

Use a tool folder outside the repository or exclude `.coverage-tools` locally; do not commit downloaded tool binaries. The original run installed the tool in a sibling workspace directory. The existing single-worker setting preserves all assertions and timing limits. CI's normal configuration is unchanged. Instrumentation changes timing overhead, so coverage results are not latency measurements.

## Evidence locations

- `TestResults/t74/t74-tests.trx`: MSTest outcomes and test definitions.
- `TestResults/t74/coverage.cobertura.xml`: raw measured coverage.
- `TestResults/wpf-checks/functional/e46e734f44364f60848eb6289116f98d/console.png`: generated dashboard capture from this execution.
- Test sources and per-file measured coverage: table below.

Raw reports are ignored local outputs and can contain absolute machine paths. Preserve them for the handoff; the committed summary is the portable report evidence.

## Limitations and next validation

Confirm T67 and T73 before signing off the T74 rehearsal. Run T77 again on the actual T76 merged-correction commit, including affected manual usability cases. A passing baseline does not approve that future commit. Names, dates, feedback, team contribution explanations and final approval must come from actual participants.

## Backend file coverage

| Product file | Lines covered / measured | Line coverage |
|---|---:|---:|
| [Alarms/AlarmManager.cs](../../FiveStack/Alarms/AlarmManager.cs) | 99/99 | 100.00% |
| [Alarms/IAlarmActions.cs](../../FiveStack/Alarms/IAlarmActions.cs) | 5/5 | 100.00% |
| [Controllers/FireSuppressionActions.cs](../../FiveStack/Controllers/FireSuppressionActions.cs) | 6/6 | 100.00% |
| [Controllers/PollingLoop.cs](../../FiveStack/Controllers/PollingLoop.cs) | 18/19 | 94.74% |
| [Controllers/PrototypeHost.cs](../../FiveStack/Controllers/PrototypeHost.cs) | 31/31 | 100.00% |
| [Controllers/SCADAController.cs](../../FiveStack/Controllers/SCADAController.cs) | 108/114 | 94.74% |
| [Devices/AirQualitySensor.cs](../../FiveStack/Devices/AirQualitySensor.cs) | 37/37 | 100.00% |
| [Devices/AlarmSystem.cs](../../FiveStack/Devices/AlarmSystem.cs) | 72/72 | 100.00% |
| [Devices/AutomaticVentilationStrategy.cs](../../FiveStack/Devices/AutomaticVentilationStrategy.cs) | 3/3 | 100.00% |
| [Devices/BackupGenerator.cs](../../FiveStack/Devices/BackupGenerator.cs) | 101/104 | 97.12% |
| [Devices/EmergencyLighting.cs](../../FiveStack/Devices/EmergencyLighting.cs) | 99/102 | 97.06% |
| [Devices/FireSuppression.cs](../../FiveStack/Devices/FireSuppression.cs) | 105/108 | 97.22% |
| [Devices/LabDoor.cs](../../FiveStack/Devices/LabDoor.cs) | 101/104 | 97.12% |
| [Devices/ManualVentilationStrategy.cs](../../FiveStack/Devices/ManualVentilationStrategy.cs) | 3/3 | 100.00% |
| [Devices/PressureSensor.cs](../../FiveStack/Devices/PressureSensor.cs) | 37/37 | 100.00% |
| [Devices/TemperatureSensor.cs](../../FiveStack/Devices/TemperatureSensor.cs) | 33/33 | 100.00% |
| [Devices/VentilationUnit.cs](../../FiveStack/Devices/VentilationUnit.cs) | 151/157 | 96.18% |
| [Logging/DataLogger.cs](../../FiveStack/Logging/DataLogger.cs) | 68/74 | 91.89% |
| [Logging/DataLoggerReceiver.cs](../../FiveStack/Logging/DataLoggerReceiver.cs) | 38/42 | 90.48% |
| [Logging/ILoggingGuard.cs](../../FiveStack/Logging/ILoggingGuard.cs) | 1/1 | 100.00% |
| [Logging/ReceivedMessage.cs](../../FiveStack/Logging/ReceivedMessage.cs) | 10/10 | 100.00% |
| [Logging/SqliteMessageStore.cs](../../FiveStack/Logging/SqliteMessageStore.cs) | 45/48 | 93.75% |
| [Messaging/MessageBus.cs](../../FiveStack/Messaging/MessageBus.cs) | 64/64 | 100.00% |
| [Messaging/Messages.cs](../../FiveStack/Messaging/Messages.cs) | 9/9 | 100.00% |
| [Program.cs](../../FiveStack/Program.cs) | 0/118 | 0.00% |
| [Simulation/InputSample.cs](../../FiveStack/Simulation/InputSample.cs) | 7/7 | 100.00% |
| [Simulation/SimulationDataReader.cs](../../FiveStack/Simulation/SimulationDataReader.cs) | 107/107 | 100.00% |

The uncovered terminal entry point is included, rather than removed to raise the percentage. Files absent from the report have no measured executable lines in this run.

## Test source links

- [AirQualitySensorTests](../../FiveStack.Tests/AirQualitySensorTests.cs)
- [AirQualityVentilationTests](../../FiveStack.Tests/AirQualityVentilationTests.cs)
- [AlarmFlowTests](../../FiveStack.Tests/AlarmFlowTests.cs)
- [BackupGeneratorTests](../../FiveStack.Tests/BackupGeneratorTests.cs)
- [DataLoggerAcceptanceTests](../../FiveStack.Tests/DataLoggerAcceptanceTests.cs)
- [DataLoggerReceiverTests](../../FiveStack.Tests/DataLoggerReceiverTests.cs)
- [DeviceCsvIntegrationTests](../../FiveStack.Tests/DeviceCsvIntegrationTests.cs)
- [EmergencyLightingTests](../../FiveStack.Tests/EmergencyLightingTests.cs)
- [FailureHandlingTests](../../FiveStack.Tests/FailureHandlingTests.cs)
- [FireSuppressionTests](../../FiveStack.Tests/FireSuppressionTests.cs)
- [LabDoorTests](../../FiveStack.Tests/LabDoorTests.cs)
- [LoggerIntegrationTests](../../FiveStack.Tests/LoggerIntegrationTests.cs)
- [MessageBusTests](../../FiveStack.Tests/MessageBusTests.cs)
- [MessageBusTimingTests](../../FiveStack.Tests/MessageBusTimingTests.cs)
- [PollingLoopTests](../../FiveStack.Tests/PollingLoopTests.cs)
- [PressureSensorTests](../../FiveStack.Tests/PressureSensorTests.cs)
- [PrototypeIntegrationTests](../../FiveStack.Tests/PrototypeIntegrationTests.cs)
- [SCADAControllerTests](../../FiveStack.Tests/SCADAControllerTests.cs)
- [SimulationDataReaderTests](../../FiveStack.Tests/SimulationDataReaderTests.cs)
- [SqliteDataLoggerTests](../../FiveStack.Tests/SqliteDataLoggerTests.cs)
- [TemperatureSensorTests](../../FiveStack.Tests/TemperatureSensorTests.cs)
- [VentilationUnitTests](../../FiveStack.Tests/VentilationUnitTests.cs)
