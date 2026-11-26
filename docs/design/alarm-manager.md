# AlarmManager design

AlarmManager keeps the source alarms raised by SITE-07's devices. It tracks whether each condition is still active and whether the operator has acknowledged it. AlarmSystem uses that information for its overall state and delegates Acknowledge and Reset through IAlarmActions.

## Inputs and retained alarms

Subscribe to TelemetryRecord on the shared MessageBus. Track the latest input state for all nine registered devices.

Keep alarms by DeviceId and ConditionId. Use separate condition IDs for a device's reading alarm and input fault, so a bad reading cannot overwrite another retained condition.

Each retained alarm includes its source, condition, active/cleared state and acknowledgement state. Retain the latest abnormal reading, unit and timestamp to explain the condition after recovery. The dashboard separately remembers when it first observes each raised condition for its "since" time. The shared types are implemented in FiveStack/Alarms and FiveStack/Messaging.

| Device update | What happens |
|---|---|
| Valid Online reading with local Alarm | Raise the reading condition if new. Keep it active while the condition continues. |
| Offline, Fault or invalid reading | Raise an input fault. Keep any earlier reading alarm retained because unavailable input cannot prove it has cleared. |
| Valid Online reading with local Normal | Clear the reading condition and any recovered input fault. Keep their records until Reset. |
| Valid Online reading with local Alarm after an input fault | Clear the input fault and keep or raise the reading condition. |
| Same condition repeated | Update the latest source information without creating another retained record or Raised event. |
| A cleared condition becomes active again | Mark it active and unacknowledged and publish Raised again. |

Use the device's local alarm for its threshold decision. Online input is usable only when its value, unit and range meet the SRS. Unknown device IDs do not create registered sources or satisfy reset checks.

## Acknowledge and Reset

Acknowledge marks every currently retained alarm as acknowledged, including ones whose conditions have already cleared. Active conditions stay active.

Reset is allowed only when:

- Every retained condition has cleared.
- Every retained alarm has been acknowledged.
- All nine source devices have valid Online readings.

A device with no sample yet also blocks Reset. If a check fails, return a reason and leave all retained records unchanged. On success, publish Reset changes and remove the retained records.

If there are no retained alarms and all sources are valid/Online, Acknowledge and Reset can return success without creating extra lifecycle events.

## Overall state

| State | Condition |
|---|---|
| Normal | No retained alarms |
| Active | At least one retained alarm is unacknowledged |
| Acknowledged | All retained alarms acknowledged and at least one condition still active |
| Cleared | All retained alarms acknowledged and all conditions cleared, awaiting Reset |

Clear-before-acknowledge stays Active until acknowledgement. A new or recurring unacknowledged condition returns the summary to Active.

## Interface and events

IAlarmActions provides these operations for AlarmSystem:

- Get the current retained alarms and overall state.
- Acknowledge the retained alarms.
- Request Reset and return whether it was accepted, with a reason if blocked.

Return copies of the retained state for callers to display. AlarmSystem handles its control-command result and telemetry using the outcome from these operations.

Publish AlarmEvent when a condition is Raised or ConditionCleared, when acknowledgement changes, and when Reset removes a retained alarm. Each event carries MessageId, TimestampUtc, Source, DeviceId, MessageType, SourceDeviceId, ConditionId, ConditionActive, Acknowledged and Lifecycle. Source is AlarmManager; device fields identify the affected source.

The dashboard combines controller telemetry with the retained-alarm snapshot from IAlarmActions. DataLogger saves the alarm events. AlarmManager reacts to device condition telemetry, including AlarmSystem's signal health. Changes to the overall alarm summary do not raise source alarms.

Keep state changes consistent if telemetry and operator actions arrive on different threads. Publish events after updating the state and releasing its lock, since handlers may publish another message. Release the telemetry subscription during shutdown.

## Tests to run

| Check | Expected result |
|---|---|
| First abnormal reading | One active, unacknowledged record and one Raised event |
| Repeat the same abnormal condition | One retained record; no repeated Raised event |
| Two devices raise conditions | Separate retained records with the correct source IDs |
| Acknowledge while a condition is active | Acknowledged flag changes; active condition remains |
| Clear before acknowledgement | Record stays unacknowledged and summary stays Active |
| Clear the last acknowledged condition | Summary becomes Cleared and records remain |
| Reset with an active condition, unacknowledged record or unavailable source, tested separately | Rejected with a reason; records unchanged |
| Reset before one of the nine devices has supplied a valid sample | Rejected |
| Reset after all gates are satisfied | Reset events published, records removed and summary Normal |
| New alarm after acknowledgement | New record is unacknowledged and summary Active |
| A cleared condition recurs before reset | Existing record becomes active/unacknowledged and publishes Raised |
| Active reading alarm followed by an input fault | Reading alarm stays retained; input fault is tracked separately |
| Valid recovery to Normal or Alarm | Input fault clears; reading condition follows the valid local alarm |
| Repeated Acknowledge or Reset with no state change | No duplicate lifecycle events |
| Inspect each event | Required fields identify the original source and correct lifecycle change |
| AlarmSystem publishes a summary update with unchanged signal health | No extra source alarm or event loop |
| An unregistered source publishes telemetry | It does not count toward the nine valid reset sources |
| Telemetry arrives during an action | State and emitted transitions remain consistent |
| Dispose the manager, then publish telemetry | No later update reaches the manager |

These cases cover T19 and prepare T54/T61. Main SRS references are REQ-FUN-014 through 017, REQ-FUN-022 through 024, REQ-INT-002 and 004, and US-09.
