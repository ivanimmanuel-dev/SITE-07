# AlarmSystem and retained alarms

AlarmSystem implements IControllableDevice. It reads AlarmSystem.csv as signal health, publishes telemetry and handles payload-free Acknowledge and Reset commands. Health below 20% raises its local alarm; invalid or unavailable input reports Unknown, keeps the last valid reading/time and blocks commands. The overall state is separate from signal health.

AlarmManager implements IAlarmActions and retains conditions by device and condition ID. Reading alarms and input faults are separate. Clearing a condition does not remove its record. Acknowledge preserves active conditions; Reset removes records only after acknowledgement, cleared conditions and valid Online readings from all nine devices. Recurrence makes an alarm unacknowledged again. Unknown device IDs do not satisfy the reset gate.

Create AlarmManager with the shared bus before polling any devices. Construct AlarmSystem with the same reader, bus and manager, then include it in SCADAController's device list:

```csharp
using var manager = new AlarmManager(bus);
using var alarms = new AlarmSystem(input, bus, manager);
// Include alarms alongside the other eight devices when constructing the controller.
```

The types are in FiveStack.Alarms and FiveStack.Devices. The application owns these instances and disposes the devices before the manager and bus.

AlarmManager publishes Raised, ConditionCleared, Acknowledged and Reset events after releasing its state lock. GetAlarms returns a snapshot. AlarmActionResult.DeliveryErrors keeps event-delivery failures separate from the accepted state change; AlarmSystem still sends its result and telemetry before reporting those failures.

ControlState reads the manager's current summary. Telemetry carries that summary on each poll and after accepted actions. A signal-health publication that changes its own retained alarm is followed by a summary refresh, so the controller ends with the correct state. Summary values never become local alarm conditions.

Run `dotnet test FiveStack.slnx --configuration Release`. AlarmFlowTests covers health boundaries, action validation, retained-alarm lifecycle, reset gates, recovery, concurrency, subscriber failures and a real nine-device CSV/controller flow.

PrototypeHost and the WPF entry point create the manager before polling and register AlarmSystem last. The terminal menu and operator console both provide acknowledgement, reset and a retained-alarm list. The dashboard distinguishes active, acknowledged, recovered and awaiting-reset conditions.
