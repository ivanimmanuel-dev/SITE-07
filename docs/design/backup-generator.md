# BackupGenerator

BackupGenerator reports fuel level and accepts Start and Stop commands. Fuel readings and the running setting are independent: reading another CSV row does not start or stop the generator.

## Input and state

Read `SimulationData/BackupGenerator.csv` through `IInputSource`. Valid Online fuel readings are finite percentages from 0 to 100. Below 20% raises the local alarm; exactly 20% is Normal. Offline, Fault or invalid input gives an Unknown local alarm and no current usable value. The device keeps its last valid value and time for stale display.

The initial control state is Stopped. Restarting the application restores that setting.

## Commands

| Action | Payload | Result |
|---|---|---|
| Start | None | Running |
| Stop | None | Stopped |

Commands require valid Online input. Repeating an accepted action is allowed. A wrong action, unexpected payload or unavailable device produces an explained rejection without changing the setting. Commands for other devices are ignored.

Each result preserves the command's ID, target and action. Accepted actions also publish updated telemetry. The device attempts both publications even when a subscriber throws, then reports the delivery failures.

## Integration and tests

Construct the device with the shared `IInputSource` and `IMessageBus`, register it with SCADAController and dispose its command subscription during shutdown.

```powershell
dotnet test FiveStack.slnx -c Release --filter "FullyQualifiedName~BackupGeneratorTests|FullyQualifiedName~DeviceCsvIntegrationTests|FullyQualifiedName~FailureHandlingTests"
```

The [controller and power-device report](../testing/scada-controller-results.md) records the initial component results.

SRS references: REQ-FUN-011, 016, 018, 024; REQ-INT-001–003.
