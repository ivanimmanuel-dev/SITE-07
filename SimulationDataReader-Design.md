# T05 - SimulationDataReader Research and Design

## Purpose

SimulationDataReader supplies repeatable condition readings for SITE-07's nine devices. Each device reads its own CSV file. SCADAController schedules one polling cycle per second, and each device requests one sample through the reader during that cycle.

The reader handles files, row validation and replay positions. Device classes evaluate their local alarms and publish telemetry through MessageBus. AlarmManager retains source alarms, and MainDashboard shows device readings and faults.

## Input files

Files use UTF-8 and the header `DeviceId,Value,Unit,Status`. Their location is `SimulationData/<DeviceId>.csv`.

| DeviceId | Unit | Valid Online value |
|---|---|---|
| TemperatureSensor | C | Any finite number |
| PressureSensor | kPa | Finite and at least 0 |
| AirQualitySensor | ppm | Finite and at least 0 |
| LabDoor | % | 0 to 100 inclusive |
| VentilationUnit | % | 0 to 100 inclusive |
| BackupGenerator | % | 0 to 100 inclusive |
| EmergencyLighting | % | 0 to 100 inclusive |
| FireSuppression | % | 0 to 100 inclusive |
| AlarmSystem | % | 0 to 100 inclusive |

Status is `Online`, `Offline` or `Fault`. Value may be empty for Offline or Fault. DeviceId must match the requested device, and Unit must match the table. Parse numeric values using invariant culture so decimal points behave consistently across team computers.

For the six controllable devices, the CSV value represents equipment condition, such as fuel, battery or actuator health. Commands change a separate control setting. Replaying the next condition reading must preserve that setting.

Example `SimulationData/TemperatureSensor.csv`:

```csv
DeviceId,Value,Unit,Status
TemperatureSensor,24,C,Online
TemperatureSensor,31,C,Online
TemperatureSensor,26,C,Online
```

## Reader interface

Proposed C# signatures for the T03 shared-interface review:

```csharp
public interface ISimulationDataReader : IDisposable
{
    SimulationReadResult ReadNext(string deviceId);
    void Reset();
}
```

`SimulationReadResult` contains the requested DeviceId, nullable Value, Unit, OperatingStatus, TimestampUtc and an optional error description. A successful Online sample has a valid value. Offline and Fault samples have no current usable value. A read or validation failure returns Fault with an explanation identifying the affected file and row where applicable.

Use the shared operating-status type agreed in T03. Each read receives a fresh UTC timestamp. Devices retain their last valid reading and its timestamp separately so that an input fault cannot make an old reading appear current.

`Reset()` closes open files and resets all read positions. The next request for each device starts at its first data row. `Dispose()` closes all open file handles during shutdown.

## Replay and validation

- Keep a separate reader and row position for each registered device. Reading one file must leave every other file's position unchanged.
- Validate the header before accepting data rows. Skip the header when replaying.
- Return one data row per request. After the final row, read the first data row on that device's next polling cycle.
- Give replayed rows new UTC timestamps even when their values repeat.
- Treat a blank data row or malformed row as a fault for that cycle. Advance to the next row on the following cycle.
- Report a missing file, unreadable file, invalid header or file with no data rows as a source fault. Retry opening and validating that file on a later cycle.
- Validate field count, device identity, unit, status and Online numeric values. Reject NaN, infinity, negative pressure or air-quality values, and percentage values outside 0 to 100.
- Return a controlled fault for the affected device while other devices continue sampling.
- On application restart, begin all files at their first data row.

The controller performs scheduled reads in order, with no overlapping polling cycles. File access stays off the WPF UI thread. During a logging fault, the controller pauses polling, so file positions remain unchanged until polling resumes.

## Device integration

For each cycle, the device receives a reader result, updates its condition and availability, evaluates its local alarm and publishes a TelemetryRecord. Invalid or unavailable input produces Unknown as the local alarm state and a source fault. AlarmManager handles retention, acknowledgement and reset.

The reader result is input data. The publishing module supplies the common MessageBus metadata and the device's control state when constructing TelemetryRecord. MainDashboard and DataLogger receive updates through their existing controller and messaging paths.

## Planned tests

| ID | Input or action | Expected result |
|---|---|---|
| SDR-01 | Read the example temperature file over four cycles | Values are 24, 31, 26, 24. Each sample has a fresh UTC timestamp. |
| SDR-02 | Alternate reads from two different device files | Each file advances only when its device is read. |
| SDR-03 | Read valid C, kPa, ppm and percentage rows | Values, units and device identities are preserved. |
| SDR-04 | Read percentage values 0, 100, -1 and 101 separately | 0 and 100 are accepted. -1 and 101 produce faults. |
| SDR-05 | Read negative temperature, pressure and air-quality values | Finite negative temperature is accepted. Negative pressure and air quality produce faults. |
| SDR-06 | Read abc, NaN and infinity as Online values | Each produces a source fault with no usable current value. |
| SDR-07 | Supply a wrong device ID, unit, status or field count | Each produces a fault identifying the affected source. |
| SDR-08 | Supply Offline and Fault rows with empty values | Availability is preserved and no current value is returned. The device reports Unknown. |
| SDR-09 | Remove a file, use an empty/header-only file, or supply an invalid header | A fault is reported while another device continues reading normally. |
| SDR-10 | Place a malformed or blank row between two valid rows | The faulty cycle is reported. The following cycle advances to the next valid row. |
| SDR-11 | Restore a missing file or correct its header | A later polling cycle reads valid data and the device reevaluates its condition. |
| SDR-12 | Reset or restart after several reads | Every device starts from its first data row. Previous file handles are closed. |
| SDR-13 | Read valid telemetry and then an invalid sample | The last valid device reading keeps its original timestamp and is labelled stale. |
| SDR-14 | Change a device control setting, then replay another condition row | The accepted control setting is preserved. |
| SDR-15 | Pause and resume polling for a logging fault | No rows are consumed during the pause. Reading resumes at the next unconsumed row. |
| SDR-16 | Dispose the reader | Input files can be reopened or replaced without a file-lock error. |

Reader tests cover parsing, replay and file handling. Device/controller integration tests cover stale display, control-setting preservation and logging pauses.

## Dependencies and requirements

T03 defines the shared interfaces and sample/status types. T20 implements this design. T28 records the automated/manual test results and peer review.

SRS references: REQ-SYS-010, REQ-FUN-002, REQ-FUN-003, REQ-FUN-004, REQ-FUN-018, REQ-FUN-021, REQ-FUN-023, REQ-FUN-025, REQ-INT-001, REQ-INT-002, REQ-INT-006 and REQ-INT-007. This design supports US-02 and the unavailable-input behaviour in US-12.

Design draft for review. The test cases above are planned.
