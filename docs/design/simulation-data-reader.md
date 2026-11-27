# SimulationDataReader design

Each device reads one sample per second from its own CSV file. SimulationDataReader keeps a separate position for each file so reading one device never advances another.

SCADAController runs the polling cycle. The reader handles files and validation, and each device uses the result to update its condition and publish telemetry.

## Files and values

Files are UTF-8 and use `SimulationData/<DeviceId>.csv` with this header:

```csv
DeviceId,Value,Unit,Status
```

| Device | Unit | Valid Online value |
|---|---|---|
| TemperatureSensor | C | Any finite number |
| PressureSensor | kPa | Finite, 0 or above |
| AirQualitySensor | ppm | Finite, 0 or above |
| LabDoor, VentilationUnit, BackupGenerator, EmergencyLighting, FireSuppression, AlarmSystem | % | 0 to 100 inclusive |

DeviceId matches the device's class name. Status is Online, Offline or Fault. Offline and Fault rows can have an empty value. Numbers use a decimal point regardless of the computer's regional settings.

For the six controllable devices, the file supplies condition readings such as fuel or signal health. Control settings are stored separately, so the next CSV row does not undo an operator's command.

## Reader operations

`IInputSource` provides:

- ReadNext(deviceId) returns the next sample for that device.
- Reset() closes open files and returns every device to its first data row.
- Dispose() releases the input files during shutdown.

A result includes DeviceId, nullable Value, Unit, OperatingStatus, TimestampUtc and a fault description when needed. Input types are in `FiveStack/Simulation`.

## Reading and faults

- Read one data row per request. After the last row, return to the first data row on the next cycle and assign a fresh UTC timestamp.
- Check the header, field count, device ID, unit, status and Online value.
- Reject nonnumeric values, NaN, infinity and values outside the ranges above.
- A malformed or blank data row produces a fault for that cycle. Move to the next row on the following cycle.
- Missing, unreadable, empty or header-only files and invalid headers produce faults. Retry that file on later cycles.
- Keep other devices running when one file fails.
- On recovery, return the next valid sample. The device reevaluates its local alarm.
- Devices retain their last valid value and timestamp; the dashboard uses them when current input is unavailable.
- On application restart, start all files from their first data rows.

The reader holds each file open and buffers reads. Changes to an open file may become visible only when its cursor reopens at the end of the file. Call Reset before checking a file replacement or removal.

Polling cycles run in order without overlapping. File access runs off the WPF UI thread. When logging pauses polling, the reader consumes no rows.

## Tests to run

| Check | Expected result |
|---|---|
| Replay temperature rows 24, 31, 26 for four cycles | 24, 31, 26, 24 with fresh timestamps |
| Alternate between two device files | Independent reading positions |
| Read valid values for every unit | Correct identity, value, unit and status |
| Read percentages 0, 100, -1 and 101 | First two accepted, last two faulted |
| Read finite negative temperature, pressure and air-quality values | Temperature accepted, pressure and air quality faulted |
| Read abc, NaN or infinity as Online | Fault with no usable current value |
| Use a wrong ID, unit, status, header or field count | Source-specific fault |
| Read Offline/Fault rows with empty values | No current usable value; device local alarm is Unknown |
| Reset the reader, remove or empty one file, then poll alongside another file | Affected source faults; the other continues |
| Put a bad row between valid rows | Fault on the bad row; next cycle advances |
| Restore a missing file or fix its header | Valid sampling resumes on a later cycle |
| Reset or restart after several reads | Every file begins at its first data row |
| Read valid data, then a fault | Old value keeps its last valid timestamp and is marked stale |
| Change a control setting, then read another row | Setting is preserved |
| Pause and resume polling | Resume from the next unconsumed row |
| Dispose the reader | Files can be reopened or replaced |

The stale display, control-setting and logging-pause checks also need the device/controller integration.

SRS references: REQ-FUN-002 through 004, 018, 021, 023, 025 and REQ-INT-001, 002, 006, 007.

## Using the reader

The implementation is in FiveStack.Simulation. Each device receives the same IInputSource and calls ReadNext with its class name during the controller's polling cycle.

```csharp
using IInputSource input = new SimulationDataReader();
InputSample sample = input.ReadNext("TemperatureSensor");
```

The default folder is SimulationData beside the executable. `FiveStack/SimulationData` holds a two-minute input scenario and is copied there when building; the integration tests use the short, predictable files in `FiveStack.Tests/Fixtures/SimulationData`. Pass a different directory to the constructor for test scenarios. PollingLoop schedules the terminal prototype once per second, and the WPF console holds scanning while a logging fault is unresolved. A reader fault carries the file path and cause, which devices pass on as `TelemetryRecord.Reason`. Devices retain their last valid reading, calculate local alarms and maintain control settings; the dashboard displays stale readings.
