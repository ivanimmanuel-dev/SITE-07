# T14 — AirQualitySensor Research and Design

**Project:** FiveStack — SITE-07  
**Component:** AirQualitySensor  
**Status:** Draft — pending T03 and T04 interface review

## 1. Test Cases

The following test cases define the expected behaviour of AirQualitySensor.

| Test ID | Test Scenario | Input / Condition | Expected Result |
|---|---|---|---|
| AQ-01 | Normal reading | 900 ppm, Online | Reading accepted; local alarm is Normal. |
| AQ-02 | Threshold boundary | 1000 ppm, Online | Reading accepted; local alarm remains Normal. |
| AQ-03 | High air-quality reading | 1001 ppm, Online | Local alarm changes to Alarm. |
| AQ-04 | Alarm condition clears | 900 ppm after 1001 ppm | Local alarm returns to Normal; AlarmManager handles any retained alarm. |
| AQ-05 | Negative reading | -5 ppm, Online | Invalid reading rejected; source fault reported. |
| AQ-06 | Nonnumeric reading | abc, Online | Invalid reading rejected; source fault reported. |
| AQ-07 | Sensor offline | Status changes to Offline | Alarm state becomes Unknown; last valid reading is marked stale. |
| AQ-08 | Invalid unit | 900 kPa | Source fault reported. |
| AQ-09 | Recovery from fault | Valid 850 ppm reading, Online | Valid telemetry resumes; local alarm is reevaluated. |
| AQ-10 | Alarm changes | Reading changes from 900 ppm to 1100 ppm | Local alarm changes from Normal to Alarm. |

## 2. Normal Readings, Alarm Conditions and Invalid Input Behaviour

### Air-Quality Readings

| Condition | Description |
|---|---|
| Normal | A valid Online reading from 0 to 1000 ppm. |
| Alarm | A valid Online reading above 1000 ppm. |
| Unknown | The sensor is Offline, Fault, or cannot provide a valid reading. |

### Invalid Input Behaviour

- Negative, nonnumeric, or non-finite readings are rejected.
- Readings with an incorrect unit are treated as invalid.
- Invalid readings produce a source fault.
- Offline or faulty readings must not be treated as valid telemetry.
- The last valid reading may remain visible but must be identified as stale.
- When valid Online readings resume, the local alarm is reevaluated.

## 3. Inputs, Outputs and AirQualitySensor Interface

### Inputs

| Input | Description |
|---|---|
| Air-quality reading | Simulated air-quality measurement in ppm. |
| Device ID | Identifies the AirQualitySensor source. |
| Operating status | Online, Offline or Fault. |
| CSV sample | Incoming simulated sensor data. |

### Outputs

| Output | Description |
|---|---|
| Air-quality value | Latest valid reading in ppm. |
| Operating status | Current Online, Offline or Fault condition. |
| Local alarm state | Normal, Alarm or Unknown. |
| Source fault | Reports invalid or unavailable sensor data. |
| Telemetry message | Sends sensor information through the shared MessageBus. |

### AirQualitySensor Interface

The AirQualitySensor component will provide operations to:

- Read and validate incoming air-quality measurements.
- Report the latest valid reading and operating status.
- Evaluate local alarm conditions.
- Identify invalid readings and source faults.
- Publish telemetry through the shared MessageBus.
- Reject unsupported control commands because AirQualitySensor is read-only.

Final C# interface signatures and shared message types will be aligned with T03 and T04.

## 4. Air-Quality Readings and Source-Alarm Requirements

- AirQualitySensor monitors simulated air-quality readings in ppm.
- Valid readings at or below 1000 ppm are considered Normal.
- Valid readings above 1000 ppm produce a local Alarm.
- The sensor reports its operating status separately from its alarm state.
- Invalid readings and unavailable telemetry produce source faults.
- AlarmManager handles retained alarms and their acknowledgement or reset.
- AirQualitySensor does not directly control other devices.
- Valid readings can be used by VentilationUnit when operating in Automatic mode.
- AirQualitySensor communicates through shared interfaces rather than directly accessing the dashboard or database.

### Simulation and Interface Requirements

- AirQualitySensor reads simulated data from `SimulationData/AirQualitySensor.csv`.
- The CSV header is `DeviceId,Value,Unit,Status`.
- The expected DeviceId is `AirQualitySensor`, and the measurement unit is `ppm`.
- The sensor processes one sample per second and restarts from the first data row after reaching the end of the file.
- Each sample receives a UTC timestamp.
- Invalid device IDs, units, headers, and malformed readings produce a source fault without stopping other devices.
- AirQualitySensor implements the shared `IMonitoredDevice` contract and remains read-only.
- Telemetry includes device identity, reading, unit, operating status, local alarm state, and timestamp.
- Valid Online readings are available to VentilationUnit when operating in Automatic mode.
- AlarmManager retains raised alarms independently of the sensor's current local alarm state.

**References:** REQ-FUN-002, REQ-FUN-003, REQ-FUN-004, REQ-FUN-009, REQ-FUN-016, REQ-INT-001, REQ-INT-002 and REQ-INT-006.
## Dependencies

- **T03:** Shared device interfaces and message definitions.
- **T04:** MessageBus design and routing.

**Status:** Design draft prepared for team review. Test cases are planned, not executed.

## Sprint 1 implementation follow-up

`FiveStack.Devices.AirQualitySensor(IInputSource, IMessageBus)` now implements
the proposed `IMonitoredDevice` from PR #22. `Poll()` publishes a
`TelemetryRecord`; `LastValidValue`, `LastValidTimestampUtc` and
`LocalAlarmState` expose monitoring state. There is no command subscription.
The controller rejects commands targeting this read-only device.
`LeslieDeviceTests` and `LeslieCsvIntegrationTests` verify thresholds, malformed
and unavailable input, recovery, CSV looping and ventilation integration.
See `Leslie-Sprint1-Notes.md` and the saved test report for executed evidence.
Shared-contract owner review and WPF display integration remain pending.
