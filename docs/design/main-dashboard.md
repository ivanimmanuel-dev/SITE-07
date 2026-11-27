# MainDashboard

## Purpose

The MainDashboard is the graphical HMI for SITE-07. Operators use it to monitor all nine devices, operate the controllable ones, and handle alarms. It runs on Windows (C#, WPF, .NET 10) and reads the same simulated inputs as the rest of the system.

![Operator console during a temperature alarm](console-temperature-alarm.png)

## Design principles

- **Grey when healthy.** Colour only appears when something needs attention: red for a problem now, amber for a problem that has recovered, flashing for anything not yet acknowledged.
- **Text and symbol, never colour alone** (REQ-USE-002). Every abnormal state has a drawn symbol and a word.
- **One instrument font.** Bahnschrift for labels, values, states and buttons; Segoe UI only for sentences.
- **Designed at [1280 × 720](console-1280x720.png)** (REQ-USE-006) and scaled uniformly up to 1.6× for larger windows.

## Layout

| Area | Contents |
|---|---|
| Header | Logo, SITE-07, alarm and offline counts (shown after the first scan), Run / Hold / Step / Rewind, clock |
| Annunciator | One lamp per device: flashing red (unacknowledged alarm), steady red (acknowledged), hatched with a flashing red frame before acknowledgement and a steady red frame afterwards (no signal or fault), amber frame (recovered), dim amber (awaiting reset) |
| Device table | One row per device (REQ-USE-001): device, health, reading, limits, condition, setting, commands. The shared "Updated" time sits in the header row |
| Alarms panel | Retained alarms, most urgent first, with Acknowledge all and Reset and a hint explaining when Reset will work |
| Last command | Target, outcome (pending, accepted, rejected, no response, cancelled) with time and reason (REQ-USE-003) |
| Event log | Newest first; follows new entries unless the operator has scrolled down to read history |
| Status bar | Scan state ("Scanning...", "Scan on hold, data from …"); logging failures with Retry logging |

## Communication interfaces

The dashboard uses these services:

- **`IController`** (implemented by SCADAController): `PollOnce()`, `SendCommand(deviceId, action, payload)`, `GetLatestTelemetry(deviceId)`, and the `TelemetryReceived` and `CommandCompleted` events. Events arrive on the publishing thread and are dispatched to the WPF UI thread.
- **`IAlarmActions`** (implemented by AlarmManager): the retained alarm list behind the alarm panel, lamps and condition column.
- **`FireSuppressionActions`**: sends Activate only after the operator confirms (REQ-USE-004).
- **`DataLogger.StatusChanged`**: logging health; a failure holds scanning, disables the scan controls and shows Retry logging (REQ-FUN-021).

## Screen states

The [startup view](console-launch.png) leaves readings blank and controls disabled until the first valid scan.

| State | Row | Condition | Lamp |
|---|---|---|---|
| Normal | Plain | Normal | Dark |
| Alarm, unacknowledged | Red tint, red reading | ▲ Alarm: Low / High | Flashing red |
| Alarm, acknowledged | Red reading | △ Alarm: Low / High, Acknowledged | Steady red |
| Recovered | Plain | ◇ Recovered | Amber frame |
| Recovered and acknowledged | Plain | ◇ Recovered, Awaiting reset | Dim amber frame |
| [Offline](console-stale-reading.png) | Hatched; last valid reading in grey with its time | No signal | Hatched; flashing red frame until acknowledged, then steady red |
| [Fault](console-device-fault.png) | Hatched; last valid reading in grey with its time | Device fault, with its cause (file and row on hover, REQ-INT-007) | Hatched; flashing red frame until acknowledged, then steady red |

Commands are disabled for offline or faulty devices (REQ-FUN-024), with a tooltip saying why. The current setting stays lit, dimmed when disabled. Activate is enabled only when Fire Suppression is Armed, and both its commands lock once it has been Activated.

## Operator test cases

| Case | Action or condition | Expected result |
|---|---|---|
| HMI-01 | Open the console at 1280 × 720 | All nine device rows and their controls fit; device names remain readable |
| HMI-02 | Step through valid samples | Each reading, range marker and local condition updates in its device row |
| HMI-03 | Step into a temperature alarm | Temperature row and lamp show an unacknowledged alarm; the alarm panel identifies the source |
| HMI-04 | Lock an Online lab door | Locked setting and accepted command feedback appear |
| HMI-05 | Unlock the door | Unlocked setting and accepted feedback appear; other device settings stay unchanged |
| HMI-06 | Submit ventilation speed 150 in Manual mode | Rejection explains the 0–100 range; the previous speed remains |
| HMI-07 | Step into an Offline sample | Last valid reading and time remain visible; unavailable controls are disabled |
| HMI-08 | Advance from unavailable input to a valid sample | Current reading and availability return; retained alarms follow acknowledgement/reset rules |
| HMI-09 | Read a malformed sample | Fault identifies the source and cause; the last valid reading remains visible |
| HMI-10 | Run scans while operating controls | The window remains responsive and command outcomes appear |

The input scenario in `FiveStack/SimulationData` supplies lost signal (20 s), a temperature alarm (41 s), an actuator fault (60 s), a pressure alarm (78 s) and an air-quality alarm (100 s). Exercise controls during valid Online input; use a malformed CSV row for HMI-09.

## Implementation

| File | Responsibility |
|---|---|
| `FiveStack.wpf/App.xaml.cs` | Startup: bus, DataLogger, AlarmManager, the nine devices and the controller |
| `FiveStack.wpf/MainWindow.xaml(.cs)` | Layout, scan timer, logging-failure handling, scaling, keyboard order |
| `FiveStack.wpf/MainDashboardViewModel.cs` | Device rows, alarm list, last command, event log and their wording |
| `FiveStack.wpf/DeviceProfiles.cs` | Display names, alarm limits and the commands each device offers |
| `FiveStack.wpf/DialogWindow.xaml(.cs)` | Fire suppression confirmation and the unsaved-messages notice |
| `FiveStack.wpf/Theme/` | Colours and styles, range bar, state symbols, window frame |
