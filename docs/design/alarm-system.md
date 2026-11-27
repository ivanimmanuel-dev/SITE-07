# AlarmSystem design

AlarmSystem monitors its signal health and shows the overall alarm state. Operators use it to acknowledge and reset alarms.

AlarmManager keeps the retained source alarms and decides whether a reset is allowed. AlarmSystem delegates these actions through IAlarmActions.

## Signal health

Read `SimulationData/AlarmSystem.csv` through IInputSource, supplied by SimulationDataReader. The short test fixture uses these rows:

```csv
DeviceId,Value,Unit,Status
AlarmSystem,100,%,Online
AlarmSystem,19,%,Online
AlarmSystem,100,%,Online
```

Signal health is 0 to 100 percent. At 20 or above, the local alarm is Normal. Below 20, it is Alarm. Offline, Fault or invalid input gives Unknown and a source fault. Keep the last valid reading and timestamp so the HMI can mark it stale.

A healthy AlarmSystem can still show Active because another device has raised an alarm.

## Overall state

| State | Condition |
|---|---|
| Normal | No retained alarms |
| Active | At least one retained alarm is unacknowledged |
| Acknowledged | All retained alarms acknowledged, with at least one condition still active |
| Cleared | All retained alarms acknowledged and all conditions cleared, awaiting Reset |

If a condition clears before acknowledgement, the summary stays Active. A new unacknowledged alarm also returns it to Active.

Summary changes update the control state and HMI. They must not raise another source alarm and repeat through the bus.

## Inputs and actions

AlarmSystem implements IControllableDevice and its monitoring contract. It reads condition samples through IInputSource and uses MessageBus for telemetry, commands and results.

- Poll the signal-health input and publish its reading, availability and local alarm.
- Read the current summary from AlarmManager.
- Handle Acknowledge and Reset through IAlarmActions.
- Return a CommandResult with the original CommandId, target, action, outcome and reason.
- Publish updated telemetry after an accepted action.

SCADAController validates requests before routing them. AlarmSystem also checks its target, supported action, payload and availability. Both actions take no value payload. Reject invalid requests or requests while the device is Offline/Fault.

Acknowledge marks all currently retained alarms as acknowledged and preserves their active conditions.

Reset removes retained alarms only when all conditions have cleared, all source devices have valid Online readings and all retained alarms are acknowledged. Otherwise, preserve the records and explain the blocked reset.

AlarmManager publishes Raised, ConditionCleared, Acknowledged and Reset events. The controller supplies HMI updates, and DataLogger stores the bus messages. The shared interfaces and message records are implemented.

## Tests to run

| Check | Expected result |
|---|---|
| Signal health 20 then 19 | Normal then Alarm |
| Invalid values such as -1, 101 or abc | Unknown local alarm and stale last valid reading |
| Offline/Fault input | Unavailable device and disabled controls |
| No retained alarms | Normal summary |
| Acknowledge an active alarm | Acknowledged summary; active condition stays retained |
| Clear before acknowledging | Active until acknowledgement, then Cleared |
| Clear the last acknowledged active condition | Cleared, with records retained |
| Reset with an active condition, an unacknowledged alarm or an unavailable source | Rejected with a reason; records stay unchanged |
| Reset with all conditions cleared, sources valid/Online and alarms acknowledged | Records removed and summary Normal |
| Raise a new alarm after acknowledging another | Active again, with both sources identifiable |
| Command addressed to another device | Ignored; no result or state change |
| Unsupported action or unexpected payload | Rejected with the same CommandId and no alarm changes |
| Request an action while AlarmSystem is Offline/Fault | Rejected; retained alarms preserved |
| Change the summary through acknowledgement, clearing and reset | HMI/telemetry update without creating a source alarm from the summary |
| Recover with valid Online signal health | Readings resume and local alarm is reevaluated; retained faults follow normal acknowledgement/reset rules |

SRS references: REQ-FUN-014 through 018, 024 and REQ-INT-001 through 004, 006.

## Connecting the alarm services

Construct AlarmManager before polling. Pass it to AlarmSystem with the shared reader and bus, and register AlarmSystem with the controller:

```csharp
using var manager = new AlarmManager(bus);
using var alarms = new AlarmSystem(input, bus, manager);
// Include alarms alongside the other eight devices when constructing the controller.
```

The application disposes devices before AlarmManager and the bus. `GetAlarms()` returns a snapshot. `AlarmActionResult.DeliveryErrors` separates event-delivery failures from an accepted state change, so AlarmSystem can still publish its result and telemetry.
