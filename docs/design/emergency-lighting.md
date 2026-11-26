# EmergencyLighting

EmergencyLighting reports battery level and accepts On and Off commands. Battery readings do not overwrite the operator's selected setting.

## Input and state

Read `SimulationData/EmergencyLighting.csv` through `IInputSource`. Valid Online battery readings are finite percentages from 0 to 100. Below 20% raises the local alarm; exactly 20% is Normal. Offline, Fault or invalid input gives an Unknown local alarm and no current usable value. The device keeps its last valid value and time for stale display.

The initial control state is Off. Restarting the application restores that setting.

## Commands

| Action | Payload | Result |
|---|---|---|
| On | None | On |
| Off | None | Off |

Commands require valid Online input. Repeating an accepted action is allowed. A wrong action, unexpected payload or unavailable device produces an explained rejection without changing the setting. Commands for other devices are ignored.

Each result preserves the command's ID, target and action. Accepted actions also publish updated telemetry. The device attempts both publications even when a subscriber throws, then reports the delivery failures.

## Integration and tests

Construct the device with the shared `IInputSource` and `IMessageBus`, register it with SCADAController and dispose its command subscription during shutdown.

```powershell
dotnet test FiveStack.slnx -c Release --filter "FullyQualifiedName~EmergencyLightingTests|FullyQualifiedName~DeviceCsvIntegrationTests|FullyQualifiedName~FailureHandlingTests"
```

The [controller and power-device report](../testing/scada-controller-results.md) records the initial component results.

SRS references: REQ-FUN-012, 016, 018, 024; REQ-INT-001–003.
