# T06 - Requirements Review and Integration Approach

## What we connect first

Start with one complete device flow so we can check the shared contracts before connecting the rest of the application.

1. Agree the T03 message types and device/input interfaces. Build and run the MSTest project from T02.
2. Connect SimulationDataReader to LabDoor and read its condition file once per second.
3. Publish LabDoor telemetry through one shared MessageBus. Deliver it to SCADAController and show it in the WPF MainDashboard.
4. Send Lock and Unlock from the HMI through the controller and bus. Check the target, result and updated setting.
5. Connect AlarmManager and AlarmSystem. Check source alarms, acknowledgement, clearing and reset.
6. Add the remaining devices through the same interfaces. Check their units, thresholds and control actions.
7. Connect DataLogger before starting simulation. Verify SQLite records, restart persistence and write-failure recovery.
8. Run the full application checks and classroom usability tasks.

Sprint 1 demonstrates the shared MessageBus with working readings and command feedback. Sprint 2 adds the complete device flows, SQLite logging and the Test Plan Sampler. Sprint 3 covers system tests, fixes and usability testing during the December 11 class.

## Requirements and responsible classes

| System requirement | Main classes or project work | Checks |
|---|---|---|
| REQ-SYS-001 - Device ownership | Nine device classes and the assignments recorded in Planner | Confirm each member owns at least one device class during the design review. |
| REQ-SYS-002 - Code and tests | Shared repository, FiveStack.Tests and manual test cases | INT-01 and the evidence records below |
| REQ-SYS-003 - C#, SOLID and patterns | Focused device/input/bus interfaces, MessageBus Observer and ventilation Strategy | Peer review, INT-02 and INT-08 |
| REQ-SYS-010 - Looped input | SimulationDataReader and all nine device classes | INT-03 and INT-04 |
| REQ-SYS-020 - Common GUI | MainDashboard and SCADAController | INT-05, INT-06, INT-15 and INT-16 |
| REQ-SYS-030 - Monitored devices | All nine device classes | INT-04, INT-05, INT-07 and INT-15 |
| REQ-SYS-040 - Device controls | Six controllable classes, SCADAController and AlarmManager | INT-06 and INT-08 through INT-10 |
| REQ-SYS-050 - Shared data structures | MessageBus, shared contracts and participating modules | INT-02, INT-05, INT-06 and INT-11 |
| REQ-SYS-060 - SQLite | DataLogger | INT-11 through INT-14 |
| REQ-SYS-070 - Usability | MainDashboard and operator workflows | INT-16 and the Week 14 usability session |

## Test inputs and expected results

These are planned integration cases. Set up each case with known device conditions and clear test records so its result can be reproduced.

| ID | Setup and action | Expected result | SRS requirements |
|---|---|---|---|
| INT-01 | Build and test a clean checkout using the documented runtime and setup steps. Review module interfaces and class assignments. | The solution builds, automated tests are discovered and run, and setup instructions identify input and database locations. Each member has a device class. | SYS-001, SYS-002, SYS-003; NFR-001, NFR-002, NFR-007, NFR-008 |
| INT-02 | Subscribe two handlers for a message type, publish once, unsubscribe one handler and publish again. Include a handler for another type. | Each active matching handler receives one delivery per publication. The removed and unrelated handlers receive none. All modules use the same bus instance. | FUN-005; INT-002 |
| INT-03 | Replay temperature values 24, 31, 26 over four cycles. Alternate reads with a second device file. | Temperature values are 24, 31, 26, 24 with fresh UTC timestamps. Each file advances independently. | FUN-002, FUN-003; INT-001 |
| INT-04 | Test missing/empty files, bad headers, wrong IDs/units, malformed values and Offline/Fault input. Correct the file or follow a bad row with a valid row. | Only the affected device faults. Its previous reading is stale and local alarm is Unknown. Other devices continue. Bad rows advance next cycle; file/header failures are retried. Valid input restores current readings. | FUN-004, FUN-016; NFR-005; INT-001, INT-007 |
| INT-05 | Read LabDoor values 100 then 19 percent and deliver telemetry through the bus and controller. Repeat for all nine devices. | HMI rows show the correct source, reading, unit, availability, alarm and last valid update. LabDoor changes from Normal to Alarm at 19. Updates arrive within two seconds. | FUN-001, FUN-016; INT-002, INT-006; NFR-003; USE-001, USE-002 |
| INT-06 | Start with an Online unlocked LabDoor and request Lock, then Unlock. Repeat with a wrong target, unsupported action, invalid payload and unavailable device. | Valid requests change only the selected device and publish updated telemetry. Results preserve CommandId. Invalid requests explain the rejection and preserve the setting. HMI shows pending and final outcomes. | FUN-006, FUN-007, FUN-018, FUN-024; INT-003; USE-003 |
| INT-07 | Sample temperature 30/31 C, pressure 95/94/115/116 kPa, air quality 1000/1001 ppm and percentage conditions 20/19. | Boundary values 30, 95, 115, 1000 and 20 are Normal. The values beyond their alarm thresholds raise source alarms. | FUN-016, FUN-017 |
| INT-08 | Request ventilation speeds 0, 100, -1, 101 and 45.5 in Manual mode. Switch to Automatic at 1000 and 1001 ppm. Lose and restore valid air-quality input. | Manual accepts only whole numbers from 0 to 100. Automatic selects 30 then 80 percent. Entry without valid input is rejected; later input loss holds the last speed until valid input resumes. | FUN-008, FUN-009, FUN-010; NFR-002 |
| INT-09 | Start/stop BackupGenerator, switch EmergencyLighting, and request FireSuppression activation while Disarmed, after arming, and after cancelling confirmation. | Valid controls publish their resulting settings. Suppression activates only when Armed and confirmed. Cancellation sends no activation command. New CSV condition readings preserve accepted settings. | FUN-011, FUN-012, FUN-013, FUN-018; USE-004 |
| INT-10 | Raise alarms from two devices, acknowledge, clear conditions and reset. Also test clear-before-acknowledge, a new alarm after acknowledgement and each blocked-reset condition separately. | Source records remain identifiable. Overall states follow Normal, Active, Acknowledged and Cleared as applicable. Reset requires cleared conditions, acknowledged alarms and valid Online sources. Blocked resets preserve records and explain why. Summary changes create no extra source alarm. | FUN-014, FUN-015, FUN-017; INT-004 |
| INT-11 | Send 10 telemetry messages, 2 commands, 2 results and 2 alarm events with distinct IDs while DataLogger is subscribed. | SQLite contains all 16 IDs once with matching metadata and every payload field. | FUN-019; INT-002 through INT-005; NFR-006 |
| INT-12 | Close and reopen the database, then retry a previously stored MessageId. Review SQL parameter usage. | Saved records survive reopening. Retrying the same ID adds no duplicate. Message values use parameterized statements. | FUN-020; INT-005; NFR-006 |
| INT-13 | Cause a database write failure, attempt another control request, then restore storage and select Retry logging. | A visible logging fault pauses polling and new commands. Pending messages are retained and saved before operation resumes. | FUN-021; NFR-005 |
| INT-14 | Start, close and restart the application. Repeat closing with pending writes that cannot finish. | Startup registers nine devices and subscribers on one bus. Restart begins files at their first rows with documented initial settings and preserves SQLite history. Normal shutdown finishes deliveries/writes and releases resources. Failed pending writes keep the application open for retry. | FUN-022, FUN-023, FUN-025 |
| INT-15 | Run all nine devices for 15 minutes, exercise controls and measure telemetry/command update times. Compare published message IDs and payloads with SQLite. | No unhandled exception occurs. The HMI stays responsive, updates appear within two seconds, and expected messages are stored. File access, polling and SQLite writes stay off the WPF UI thread. | NFR-003, NFR-004, NFR-009 |
| INT-16 | Check labels, alarm states, command feedback and keyboard controls at 1280 by 720 and 100% scaling. Give first-time users the three SRS operator tasks. | Controls remain readable/reachable, focus is visible, and state information includes text or symbols. Each operator task can be completed unassisted within two minutes. Record completion, time, errors, help and comments. | USE-001 through USE-007; SYS-070 |

Requirement prefixes in the table stand for REQ-SYS, REQ-FUN, REQ-NFR, REQ-INT and REQ-USE from the SRS.

## Test evidence

Keep the evidence in the shared GitHub repository.

- Put automated reader, device and integration tests in FiveStack.Tests. Test failures must fail the test run.
- Save reusable CSV scenarios under `Tests/TestData/` with the expected reading order and conditions.
- Save manual results under `Tests/Results/`, grouped by test session.
- For each result, record the case ID, commit SHA, date, setup, expected result, actual result and pass/fail outcome. Link the relevant CI run, screenshot or database query output.
- For SQLite checks, save the expected message IDs and the query results showing their metadata and payloads.
- Record defects in GitHub issues with reproduction steps and the related test ID. Add the fix and retest result to the PR.

The evidence locations and shared contracts need team review. Keep this task in progress until the team has agreed the approach. Passing builds and written cases become completion evidence when their tests have actually run.
