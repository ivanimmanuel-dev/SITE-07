# AirQualitySensor

AirQualitySensor reads simulated air quality in ppm and publishes its current reading and local alarm through the shared MessageBus. It is read-only. VentilationUnit uses its valid telemetry to select the speed in Automatic mode.

## Input and alarm

Read `SimulationData/AirQualitySensor.csv` through `IInputSource`. The header is `DeviceId,Value,Unit,Status`; the expected ID is AirQualitySensor and the unit is ppm.

| Input | Local alarm |
|---|---|
| Online, finite value from 0 to 1000 ppm | Normal |
| Online, finite value above 1000 ppm | Alarm |
| Offline, Fault or invalid input | Unknown |

The reader validates identity, unit, header, status and numeric range. Missing files and malformed rows fault that source while other devices continue. Devices pass the reader's fault description through `TelemetryRecord.Reason`.

The device keeps its last valid value and timestamp. When input becomes unavailable, the dashboard uses its retained reading for stale display. A later valid reading restores the local alarm calculation. AlarmManager retains any raised source alarm until acknowledgement and reset.

## Interface

AirQualitySensor implements `IMonitoredDevice`. Each `Poll()` reads one sample, evaluates the local alarm and publishes telemetry with the device ID, value, ppm unit, operating status, local alarm and UTC sample time. ControlState is empty.

The application schedules polls once per second. SimulationDataReader keeps independent file positions and loops at the end with fresh timestamps. SCADAController rejects commands aimed at this read-only sensor.

## Test cases

| ID | Check | Expected result |
|---|---|---|
| AQ-01 | 900 ppm, Online | Valid reading, Normal |
| AQ-02 | 1000 ppm, Online | Normal at the boundary |
| AQ-03 | 1001 ppm, Online | Alarm |
| AQ-04 | 900 ppm after 1001 | Local condition returns to Normal; retained alarm remains for acknowledgement/reset |
| AQ-05 | Negative value | Fault |
| AQ-06 | Nonnumeric or non-finite value | Fault |
| AQ-07 | Valid reading followed by Offline | Unknown local alarm; last valid value and time retained |
| AQ-08 | Incorrect unit | Fault |
| AQ-09 | Valid reading after a fault | Fresh telemetry and reevaluated local alarm |
| AQ-10 | 900 ppm followed by 1100 | Normal then Alarm; Automatic ventilation can use the new reading |

Run `AirQualitySensorTests` for component checks and `AirQualityVentilationTests` for the CSV-to-ventilation flow.

Recorded validation: November 8, 2026, .NET SDK 10.0.403; 224 suite cases passed with none failed or skipped. The [full-suite TRX](../testing/release-suite-2026-11-08.trx) includes these component tests.

SRS references: REQ-FUN-002–004, 009, 016, 024; REQ-INT-001, 002, 006.
