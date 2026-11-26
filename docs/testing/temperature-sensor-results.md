# TemperatureSensor test results

Automated results for T44. The Actual column comes from a real `dotnet test` run.

| Item | Value |
|---|---|
| Code tested | commit `461b13d` |
| Date | 2026-11-25 |
| Environment | Windows 11, .NET SDK 11.0.100 (project targets net10.0) |
| Command | `dotnet test FiveStack.slnx --configuration Release --filter "FullyQualifiedName~TemperatureSensorTests"` |
| Result | 12 tests (17 cases with data rows), all passed |

The checks follow the "Tests to run" table in `docs/design/temperature-sensor.md`. The main SRS references are REQ-FUN-001, 002, 016 and 024, and REQ-INT-001 and 002. The alarm threshold is strictly above 30 degrees Celsius.

## Test cases

| ID | Test | Cases | Design check | Actual |
|---|---|---|---|---|
| TS-01 | `Replay_24_31_26_24_GivesNormalAlarmNormalNormal` | 1 | Replay 24, 31, 26, 24 gives Normal, Alarm, Normal, Normal, each reading published as read | Pass |
| TS-02 | `Poll_AlarmBoundary` | 5 | 29 and 30 are Normal, 30.01 and 31 are Alarm, and a finite negative value (-5) is accepted and Normal | Pass |
| TS-03 | `Poll_OfflineOrFault_UnknownWithNoValue` | 2 | Offline, then Fault: Unknown local alarm and no usable value | Pass |
| TS-04 | `Poll_OnlineSampleWithoutFiniteValue_TreatedAsFault` | 1 | An Online sample with no finite value is treated as a Fault | Pass |
| TS-05 | `Poll_ValidThenInvalid_KeepsLastValidReadingAndTime` | 1 | After a valid reading, an invalid one keeps the last valid value and its timestamp | Pass |
| TS-06 | `Poll_RecoveryAfterFault_ReevaluatesAlarm` | 1 | A valid Online reading after a fault reevaluates the local alarm | Pass |
| TS-07 | `Poll_SameValueTwice_PublishesTwoMessages` | 1 | Polling twice with the same value publishes two telemetry messages | Pass |
| TS-08 | `Poll_PublishesAgreedFields` | 1 | Source and DeviceId are TemperatureSensor, the unit is C and ControlState is empty | Pass |
| TS-09 | `Poll_ReadsOnlyItsOwnDevice` | 1 | The sensor reads only TemperatureSensor input | Pass |
| TS-10 | `Command_AimedAtSensor_ProducesNoResult` | 1 | A command aimed at TemperatureSensor produces no result; rejecting it is the controller's job | Pass |
| TS-11 | `Poll_WithAnotherDeviceFailing_StillPublishes` | 1 | With another device's input failing, TemperatureSensor keeps publishing normally | Pass |
| TS-12 | `Constructor_NullDependencies_Throw` | 1 | A missing input source or bus is rejected at construction | Pass |

## Checked in other test classes

These design checks need more than the sensor, so they are covered in the integration tests. They are part of the full run, not the filtered run above.

| Check | Test |
|---|---|
| The shipped CSV file gives 24, 31, 26, 24 with the alarm only at 31 | `PrototypeIntegrationTests.TemperatureReplay_24_31_26_24_WithAlarmOnlyAt31` |
| The controller rejects a command sent to the read-only sensor | `PrototypeIntegrationTests.RejectedRequests_ReadOnlySensorUnknownDeviceUnsupportedActionAndBadSpeed` |
| Alarm events and retained alarms for all nine devices, including TemperatureSensor | `AlarmFlowTests.RealNineDeviceCsvFlow_AcknowledgesClearsAndResets` |

## Not covered by these results

- How the temperature reading and alarm look on the dashboard. The WPF prototype shows TemperatureSensor, but its display has no automated test and still needs a manual check.
- The Test Plan Sampler cases for the Sprint 2 demonstration.
