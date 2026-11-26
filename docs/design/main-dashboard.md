# FiveStack MainDashboard — WPF Operator Console

## 1. Purpose

The MainDashboard is the graphical HMI for SITE-07. Operators use it to monitor all nine devices, operate the controllable ones, and handle alarms. It runs on Windows (C#, WPF, .NET 10) and reads the same simulated inputs as the rest of the system.

![Operator console during a temperature alarm](console-temperature-alarm.png)

## 2. Design principles

- **Grey when healthy.** Colour only appears when something needs attention: red for a problem now, amber for a problem that has recovered, flashing for anything not yet acknowledged.
- **Text and symbol, never colour alone** (REQ-USE-002). Every abnormal state has a drawn symbol and a word.
- **One instrument font.** Bahnschrift for labels, values, states and buttons; Segoe UI only for sentences.
- **Designed at 1280 × 720** (REQ-USE-006) and scaled uniformly up to 1.6× for larger windows.

## 3. Layout

| Area | Contents |
|---|---|
| Header | Logo, SITE-07, alarm and offline counts (shown after the first scan), Run / Hold / Step / Rewind, clock |
| Annunciator | One lamp per device: flashing red (unacknowledged alarm), steady red (acknowledged), hatched with a red frame (no signal or fault), amber frame (recovered), dim amber (awaiting reset) |
| Device table | One row per device (REQ-USE-001): device, health, reading, limits, condition, setting, commands. The shared "Updated" time sits in the header row |
| Alarms panel | Retained alarms, most urgent first, with Acknowledge all and Reset and a hint explaining when Reset will work |
| Last command | Target, outcome (pending, accepted, rejected, no response, cancelled) with time and reason (REQ-USE-003) |
| Event log | Newest first; follows new entries unless the operator has scrolled down to read history |
| Status bar | Scan state ("Scanning...", "Scan on hold, data from …"); logging failures with Retry logging |

## 4. Communication interfaces

The dashboard depends only on interfaces (REQ-INT-006):

- **`IController`** (implemented by SCADAController): `PollOnce()`, `SendCommand(deviceId, action, payload)`, `GetLatestTelemetry(deviceId)`, and the `TelemetryReceived` and `CommandCompleted` events. Events arrive on the publishing thread and are dispatched to the WPF UI thread.
- **`IAlarmActions`** (implemented by AlarmManager): the retained alarm list behind the alarm panel, lamps and condition column.
- **`FireSuppressionActions`**: sends Activate only after the operator confirms (REQ-USE-004).
- **`DataLogger.StatusChanged`**: logging health; a failure holds scanning, disables the scan controls and shows Retry logging (REQ-FUN-021).

## 5. Screen states

| State | Row | Condition | Lamp |
|---|---|---|---|
| Normal | Plain | Normal | Dark |
| Alarm, unacknowledged | Red tint, red reading | ▲ Alarm: Low / High | Flashing red |
| Alarm, acknowledged | Red reading | △ Alarm: Low / High, Acknowledged | Steady red |
| Recovered | Plain | ◇ Recovered | Amber frame |
| Recovered and acknowledged | Plain | ◇ Recovered, Awaiting reset | Dim amber frame |
| Offline | Hatched; last valid reading in grey with its time | No signal | Hatched, red frame |
| Fault | Hatched; last valid reading in grey with its time | Device fault, with its cause (file and row on hover, REQ-INT-007) | Hatched, red frame |

Commands are disabled for offline or faulty devices (REQ-FUN-024), with a tooltip saying why. The current setting stays lit, dimmed when disabled. Activate is enabled only when Fire Suppression is Armed, and both its commands lock once it has been Activated.

## 6. Operator test cases

- HMI-01: The dashboard displays all configured devices.
- HMI-02: Telemetry updates the correct device.
- HMI-03: Alarms trigger visible warnings.
- HMI-04: Lock commands produce feedback.
- HMI-05: Unlock commands update the displayed state.
- HMI-06: Invalid commands display rejection messages.
- HMI-07: Offline devices display unavailable status.
- HMI-08: Device recovery restores normal monitoring.
- HMI-09: Invalid readings are handled correctly.
- HMI-10: Repeated telemetry updates do not freeze the dashboard.

The demonstration scenario in `FiveStack/SimulationData` exercises each of these within two minutes: lost signal (20 s), a temperature alarm (41 s), an actuator fault (60 s), a pressure alarm (78 s) and an air-quality alarm (100 s).

## 7. Implementation

| File | Responsibility |
|---|---|
| `FiveStack.wpf/App.xaml.cs` | Startup: bus, DataLogger, AlarmManager, the nine devices and the controller |
| `FiveStack.wpf/MainWindow.xaml(.cs)` | Layout, scan timer, logging-failure handling, scaling, keyboard order |
| `FiveStack.wpf/MainDashboardViewModel.cs` | Device rows, alarm list, last command, event log and their wording |
| `FiveStack.wpf/DeviceProfiles.cs` | Display names, alarm limits and the commands each device offers |
| `FiveStack.wpf/DialogWindow.xaml(.cs)` | Fire suppression confirmation and the unsaved-messages notice |
| `FiveStack.wpf/Theme/` | Colours and styles, range bar, state symbols, window frame |

## 8. Original wireframe

The Sprint 1 wireframe below planned the nine-device layout. The console replaced its device cards with one row per device to meet REQ-USE-001.

![MainDashboard Sprint 1 wireframe](main-dashboard-wireframe.png)
