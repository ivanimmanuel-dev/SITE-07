# T15 - AlarmSystem Research and Design

## What AlarmSystem does

AlarmSystem shows the overall alarm state and handles the operator's Acknowledge and Reset requests. It also monitors its own simulated signal health.

AlarmManager owns the retained source alarms and decides whether a reset is allowed. AlarmSystem reads that summary and delegates actions through IAlarmActions.

## Signal-health input

Read `SimulationData/AlarmSystem.csv` through IInputSource, supplied by SimulationDataReader. The header is `DeviceId,Value,Unit,Status`.

```csv
DeviceId,Value,Unit,Status
AlarmSystem,100,%,Online
AlarmSystem,19,%,Online
AlarmSystem,100,%,Online
```

The value is signal health from 0 to 100 percent. At 20 percent or above, the local alarm is Normal. Below 20 percent, it is Alarm. Offline, Fault or invalid input makes the local alarm Unknown and raises a source fault. The last valid reading keeps its original timestamp and is shown as stale.

Signal health and the overall alarm state are separate. A healthy AlarmSystem can display Active because another device has raised an alarm.

## Overall alarm state

Use AlarmManager's retained conditions and acknowledgement state.

| State | When it applies |
|---|---|
| Normal | No alarms are retained. |
| Active | At least one retained alarm is unacknowledged, even if its condition has already cleared. |
| Acknowledged | All retained alarms are acknowledged and at least one condition remains active. |
| Cleared | All retained alarms are acknowledged and all their conditions have cleared. They remain retained until Reset succeeds. |

A new unacknowledged alarm changes the summary to Active. Clearing a condition preserves its acknowledgement state and retained record.

Changes to this summary update the HMI and AlarmSystem control state. Source alarms come from device conditions and faults. A summary update must not create another source alarm and repeat through the bus.

## Interfaces and responsibilities

AlarmSystem implements IControllableDevice, including its inherited monitoring contract. It uses IInputSource for samples and the shared MessageBus for telemetry, commands and results.

| Operation | Input | Output |
|---|---|---|
| Poll condition | Next sample for AlarmSystem | Updated signal health, availability and local alarm in TelemetryRecord |
| Read alarm summary | Current retained-alarm summary from AlarmManager | Normal, Active, Acknowledged or Cleared as the control state |
| Handle Acknowledge | ControlCommand addressed to AlarmSystem | CommandResult and updated telemetry after acceptance |
| Handle Reset | ControlCommand addressed to AlarmSystem | Accepted result with updated telemetry, or rejected result with a reason |

IAlarmActions provides acknowledgement, reset and access to the current summary. AlarmManager implements those operations. Final C# signatures and shared message types will be agreed in T03/T04.

AlarmManager publishes the Raised, ConditionCleared, Acknowledged and Reset events. AlarmSystem uses the resulting current summary for its control state. MainDashboard receives its view through SCADAController, and DataLogger records the bus messages.

## Acknowledge and Reset

1. SCADAController validates the request and publishes a ControlCommand for AlarmSystem.
2. AlarmSystem checks the target, action, payload and its current availability.
3. Acknowledge marks all currently retained alarms as acknowledged. Their active conditions stay recorded.
4. Reset removes retained alarms only when all retained conditions have cleared, all retained alarms are acknowledged, and all source devices are Online with valid readings.
5. A blocked reset returns a reason and preserves the retained alarms. Example reasons are an active condition, an unacknowledged alarm or an unavailable source.
6. Each result preserves the original CommandId, target and action. After an accepted action, AlarmSystem publishes its updated telemetry.

Acknowledge and Reset take no value payload. Unsupported actions, unexpected payloads, wrong targets and requests while AlarmSystem is unavailable are rejected. The HMI disables controls while the device is Offline or Fault, and the controller/device enforce the same check.

## Planned tests

| ID | Setup and action | Expected result |
|---|---|---|
| AS-01 | Sample signal health at 20, then 19 percent | Local alarm is Normal at 20 and Alarm at 19. |
| AS-02 | Sample -1, 101 or a nonnumeric Online value | Input is faulted, local alarm is Unknown and the last valid reading is stale. |
| AS-03 | Read Offline and Fault rows with empty values | Device is unavailable, local alarm is Unknown and controls are disabled. |
| AS-04 | Start with no retained alarms | Overall state is Normal. |
| AS-05 | Raise a source alarm, then acknowledge it while active | Overall state changes from Active to Acknowledged. The condition remains active and retained. |
| AS-06 | Clear a condition before acknowledging its alarm | Overall state remains Active. Acknowledgement changes it to Cleared. |
| AS-07 | Acknowledge all alarms, then clear the last active condition | Overall state becomes Cleared. Records remain until Reset. |
| AS-08 | Reset with an active condition, an unacknowledged alarm or an unavailable source, tested separately | Reset is rejected with the relevant reason and retained records stay unchanged. |
| AS-09 | Reset after all conditions clear, all sources are valid and Online, and all alarms are acknowledged | Reset succeeds, retained alarms are removed and the overall state becomes Normal. |
| AS-10 | Raise a second source alarm after acknowledging the first | Overall state returns to Active and both sources remain identifiable. |
| AS-11 | Send an unsupported action, unexpected payload or wrong target | Command is rejected with its original CommandId and no alarm changes. |
| AS-12 | Send an action while AlarmSystem is Offline or Fault | Command is rejected and retained alarms stay unchanged. |
| AS-13 | Change the overall state through acknowledgement, clearing and reset | HMI and telemetry update without creating a new source alarm from the summary. |
| AS-14 | Recover from an invalid signal-health sample with valid Online input | Current readings resume and the local alarm is reevaluated. AlarmManager retains the earlier fault until acknowledgement and reset rules are satisfied. |

Use unit tests for local states and command delegation, and integration tests for AlarmManager, bus messages and HMI feedback. These are planned cases for implementation and testing.

## Related work

T03 and T04 provide the shared contracts and messaging design. T19 covers AlarmManager's retained-alarm logic. T38 implements AlarmSystem, and T47 records its tests and peer review.

SRS references: REQ-FUN-001, REQ-FUN-002, REQ-FUN-004, REQ-FUN-006, REQ-FUN-014 through REQ-FUN-018, REQ-FUN-024, REQ-INT-001 through REQ-INT-004 and REQ-INT-006. The operator behaviour supports US-09.
