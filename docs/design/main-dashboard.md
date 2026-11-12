# FiveStack MainDashboard — WPF HMI Design

## 1. Purpose

The MainDashboard will provide a graphical interface for operators to monitor and control devices within the FiveStack SCADA system. It will display device readings, operating conditions, alarms, and command results.

## 2. Dashboard Layout

The dashboard will include:

- Device cards displaying readings, units, and operating status.
- Alarm indicators for abnormal device conditions.
- Lock and Unlock buttons for the LabDoor.
- A command feedback section displaying successful or rejected commands.
- Device health indicators showing Online, Offline, or Fault conditions.
- Timestamps showing when readings were recorded.

## 3. Communication Interfaces

The MainDashboard will communicate with the existing SCADAController.

- **TelemetryReceived:** Receives updated device readings and status.
- **CommandCompleted:** Receives command results and rejection messages.
- **PollOnce():** Requests updated simulated device readings.
- **SendCommand():** Sends operator commands to supported devices.

The dashboard will use TelemetryRecord to display device information and CommandResult to display command outcomes.

## 4. Screen States and Feedback

- **Online:** Display current valid device readings.
- **Offline:** Indicate that the device is unavailable.
- **Fault:** Display a device fault warning.
- **Alarm:** Highlight abnormal readings.
- **Unknown:** Display an unavailable reading indicator.
- **Command Accepted:** Display the resulting control state.
- **Command Rejected:** Display the rejection reason.

## 5. Planned Operator Test Cases

- HMI-01: Verify that the dashboard displays all configured devices.
- HMI-02: Verify that telemetry updates the correct device.
- HMI-03: Verify that alarms trigger visible warnings.
- HMI-04: Verify that Lock commands produce feedback.
- HMI-05: Verify that Unlock commands update the displayed state.
- HMI-06: Verify that invalid commands display rejection messages.
- HMI-07: Verify that offline devices display unavailable status.
- HMI-08: Verify that device recovery restores normal monitoring.
- HMI-09: Verify that invalid readings are handled correctly.
- HMI-10: Verify that repeated telemetry updates do not freeze the dashboard.

## 6. Dependencies

- T03: Device telemetry integration.
- T08: SCADA controller and command integration.

## 7. Implementation Plan

The MainDashboard will use WPF XAML for its graphical interface and C# for application logic. Device monitoring will be separated from command execution to maintain a responsive and organized operator interface.

## 8. HMI Wireframe

![MainDashboard Wireframe](main-dashboard-wireframe.png)

The dashboard layout includes:
- Device cards for readings and operating status.
- Lock and Unlock controls for LabDoor.
- Visual alarm indicators.
- Command and event feedback.
- System connectivity and health information.

All readings and statuses in the wireframe are
illustrative and will be populated using
SCADAController telemetry during implementation.

The wireframe shows the planned nine-device dashboard. The Sprint 1 WPF prototype connects LabDoor and TemperatureSensor.
