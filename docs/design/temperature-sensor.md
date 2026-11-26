# TemperatureSensor design

TemperatureSensor is a read-only device. Each polling cycle it gets one temperature sample, works out its local alarm and publishes telemetry on the shared MessageBus.

It takes no commands. SCADAController rejects any control request aimed at a sensor, so TemperatureSensor never subscribes to commands.

## Reading and alarm

Read `SimulationData/TemperatureSensor.csv` through IInputSource, supplied by SimulationDataReader. The short test fixture uses these rows:

```csv
DeviceId,Value,Unit,Status
TemperatureSensor,24,C,Online
TemperatureSensor,31,C,Online
TemperatureSensor,26,C,Online
```

The unit is C. Any finite Online value is valid, including negative values. NaN, infinity and non-numeric values are rejected by the reader as faults.

| Input | Local alarm |
|---|---|
| Online, 30 C or below | Normal |
| Online, above 30 C | Alarm |
| Offline, Fault or invalid | Unknown, with a source fault |

The device only reports its own local alarm. AlarmManager decides when to raise, retain or clear a source alarm and publishes the AlarmEvent. TemperatureSensor does not publish alarm events.

Keep the last valid reading and its timestamp separately. When the input is unavailable, the HMI can label that reading as stale.

## Interface

TemperatureSensor implements IMonitoredDevice and uses these:

- IInputSource to read its sample each cycle.
- IMessageBus to publish telemetry.

Each cycle it publishes one TelemetryRecord:

| Field | Value |
|---|---|
| Source and DeviceId | TemperatureSensor |
| Value | The reading, or null when unavailable |
| Unit | C |
| OperatingStatus | Online, Offline or Fault |
| LocalAlarmState | Normal, Alarm or Unknown |
| ControlState | Empty, because it is read-only |

The device publishes every cycle, even when the value has not changed, because DataLogger must store every message. It never uses WPF controls or SQLite directly. The shared bus and message types are implemented in FiveStack/Messaging.

## Tests to run

| Check | Expected result |
|---|---|
| Replay 24, 31, 26, 24 | Normal, Alarm, Normal, Normal; each reading published as read |
| Read 29, 30 and 31 | 29 and 30 Normal, 31 Alarm |
| Read a finite negative value such as -5 | Accepted and Normal |
| Read Offline, then Fault | Unknown local alarm and no usable value |
| Read a valid value, then an invalid one | Old value kept with its timestamp and marked stale |
| Recover with a valid Online reading | Local alarm is reevaluated from the new value |
| Poll twice with the same value | Two telemetry messages |
| Check every published telemetry | Source and DeviceId are TemperatureSensor, unit is C, ControlState is empty |
| Publish a command aimed at TemperatureSensor | The sensor publishes no result; rejecting it is the controller's job |
| Run beside a failing LabDoor file | TemperatureSensor keeps publishing normally |

The alarm event and rejected-command checks also need AlarmManager and SCADAController.

This covers T24 and prepares T40 and T44. Main SRS references are REQ-FUN-001, 002, 016 and 024, and REQ-INT-001 and 002.
