# VentilationUnit test results

Recorded component results for T56, followed by references to related integration tests.

| Item | Value |
|---|---|
| Code tested | commit `461b13d` |
| Date | 2026-11-25 |
| Environment | Windows 11, .NET SDK 11.0.100 (project targets net10.0) |
| Command | `dotnet test FiveStack.slnx --configuration Release --filter "FullyQualifiedName~VentilationUnitTests"` |
| Result | 50 tests (70 cases with data rows), all passed |

The checks follow the "Tests to run" table in `docs/design/ventilation-unit.md`. The main SRS references are REQ-FUN-008 to 010, 016, 018 and 024, and REQ-NFR-002 and REQ-INT-002 and 003. Fan health alarms below 20 percent. Automatic mode runs the fan at 30 percent up to 1000 ppm and at 80 percent above it.

## Test cases

| ID | Group | Test | Cases | Design check | Actual |
|---|---|---|---|---|---|
| VU-01 | Startup | `Startup_IsManualAt30Percent` | 1 | Starts in Manual at 30 percent | Pass |
| VU-02 | Startup | `BeforeFirstPoll_CommandsAreRejectedAndNothingChanges` | 1 | Commands before the first reading are rejected and nothing changes | Pass |
| VU-03 | Startup | `BeforeFirstPoll_AirQualityIsRemembered` | 1 | An air-quality reading of 1500 ppm that arrives before the first fan reading is remembered: Automatic is rejected until the fan reading arrives, then accepted at 80 percent | Pass |
| VU-04 | Startup | `FirstSampleOffline_CommandsRejectedAsOffline` | 1 | A first sample that is Offline rejects commands as Offline | Pass |
| VU-05 | Manual speed | `SetSpeed_ValidWholeNumber_Accepted` | 3 | Speeds 0, 100 and 45 are accepted | Pass |
| VU-06 | Manual speed | `SetSpeed_WholeValuedDouble_Accepted` | 1 | A whole-valued double (45.0) is accepted and shows Manual 45% | Pass |
| VU-07 | Manual speed | `SetSpeed_Invalid_RejectedAndLastSpeedKept` | 1 | -1, 101, 45.5, text, empty, null, NaN, infinity and a very large number are each rejected and the last accepted speed stays | Pass |
| VU-08 | Manual speed | `SetSpeed_InAutomatic_RejectedAndSpeedUnchanged` | 1 | Setting a speed while in Automatic is rejected | Pass |
| VU-09 | Mode | `SetMode_InvalidPayload_Rejected` | 4 | "manual", "Auto", empty and null modes are rejected and the setting is unchanged | Pass |
| VU-10 | Mode | `SetMode_WrongPayloadType_Rejected` | 1 | A payload that is not text is rejected and the setting is unchanged | Pass |
| VU-11 | Mode | `SwitchAutomaticToManualThenSetSpeed_Shows45` | 1 | Switching Automatic at 80 to Manual and setting 45 shows Manual at 45 | Pass |
| VU-12 | Mode | `SwitchToManualWithoutSettingSpeed_KeepsCurrentSpeed` | 1 | Switching to Manual without a speed keeps the current speed | Pass |
| VU-13 | Mode | `RepeatedSpeedOrMode_Accepted` | 1 | Repeating the same speed or mode is accepted | Pass |
| VU-14 | Commands | `UnknownAction_RejectedWithSameCommandId` | 1 | An unknown action is rejected with the same CommandId | Pass |
| VU-15 | Commands | `CommandForAnotherDevice_IsIgnored` | 1 | A command for another device is ignored and no result is published | Pass |
| VU-16 | Commands | `AcceptedCommand_PublishesResultThenTelemetry` | 1 | An accepted command publishes a result and then updated telemetry | Pass |
| VU-17 | Commands | `RejectedCommand_PublishesResultOnly` | 1 | A rejected command publishes a result only | Pass |
| VU-18 | Commands | `FirstValidSample_ThenAcceptedCommandAlwaysPublishesTelemetry` | 1 | An accepted command always publishes telemetry after the first valid sample | Pass |
| VU-19 | Automatic | `Automatic_At1000ThenAbove_Gives30Then80` | 1 | Automatic with 1000 ppm gives 30, then 1001 ppm gives 80 | Pass |
| VU-20 | Automatic | `Automatic_ZeroPpm_IsValid` | 1 | A reading of exactly 0 ppm is valid and gives 30 | Pass |
| VU-21 | Automatic | `Automatic_WithNoReading_RejectedAndUnchanged` | 1 | Selecting Automatic with no valid air-quality reading is rejected | Pass |
| VU-22 | Automatic | `Automatic_WithOfflineOrFaultReading_Rejected` | 1 | Selecting Automatic with an Offline or Fault reading is rejected | Pass |
| VU-23 | Automatic | `Automatic_WithOnlineButInvalidReading_Rejected` | 6 | NaN, plus and minus infinity, -1 ppm and readings not in ppm are each rejected, mode and speed unchanged | Pass |
| VU-24 | Automatic | `Automatic_OnlineReadingWithNullValue_Rejected` | 1 | An Online reading with no value is rejected | Pass |
| VU-25 | Automatic | `Automatic_InvalidReadingWhileRunning_HoldsSpeedAndShowsInputUnavailable` | 4 | An invalid reading while at 80 keeps 80 and shows Input unavailable | Pass |
| VU-26 | Automatic | `Automatic_InputFaultThenValidReading_HoldsThenFollowsAgain` | 1 | A valid reading after an invalid one clears Input unavailable and the speed follows the reading | Pass |
| VU-27 | Automatic | `Automatic_InputUnavailableMessageRepeated_PublishesOnlyOnce` | 1 | A repeated "air quality unavailable" reading publishes nothing new | Pass |
| VU-28 | Automatic | `Automatic_ReadingThatDoesNotChangeSpeed_PublishesNothing` | 1 | A reading that leaves the speed unchanged publishes nothing | Pass |
| VU-29 | Automatic | `Automatic_AboveThreshold_SpeedChangeIsPublishedAsTelemetry` | 1 | A speed change from air quality is published as telemetry | Pass |
| VU-30 | Automatic | `Strategies_ChooseSpeedAsDesigned` | 1 | Manual keeps the set speed; Automatic gives 30 at 1000 ppm and 80 above it, and holds the current speed when there is no reading | Pass |
| VU-31 | Automatic | `Manual_IgnoresAirQualityChanges` | 1 | Air-quality changes do not move the speed in Manual | Pass |
| VU-32 | Air-quality fault | `AirQualityChangeWhileFanOffline_ReportsOfflineWithNoValue` | 1 | An air-quality change while the fan is Offline reports Offline with no value | Pass |
| VU-33 | Air-quality fault | `AirQualityChangeAfterValidFan70ThenUnavailableFan_KeepsStatusAndHasNoOldValue` | 2 | After a valid fan reading, Offline or Fault telemetry keeps its status and carries no current value; the device retains the last valid reading separately | Pass |
| VU-34 | Air-quality fault | `FanOfflineWhileAutomatic_StillFollowsAirQualityWhenBackOnline` | 1 | After the fan goes to Fault in Automatic at 80 and air quality drops to 500 ppm, the speed becomes 30 once the fan is back Online | Pass |
| VU-35 | Fan health | `Poll_FanHealthAlarmBoundary` | 4 | Health 20 and 100 are Normal, 19 and 0 are Alarm | Pass |
| VU-36 | Fan health | `Poll_OnlineFanHealthOutOfRange_TreatedAsFault` | 3 | Health 101, -1 and NaN are treated as a Fault | Pass |
| VU-37 | Fan health | `Poll_FanValidThenFault_KeepsLastValidReadingAndTime` | 1 | After a valid reading, a Fault keeps the last valid value and its timestamp | Pass |
| VU-38 | Fan health | `FanOfflineOrFault_UnknownAlarmAndEveryRequestRejected` | 2 | An Offline or Fault fan gives an Unknown alarm and every request is rejected | Pass |
| VU-39 | Fan health | `FanRecovers_RequestsWorkAgain` | 1 | When the fan recovers, requests work again | Pass |
| VU-40 | Fan health | `NextFanRow_DoesNotChangeModeOrSpeed` | 1 | Reading another fan-health row does not change the mode or speed | Pass |
| VU-41 | Telemetry | `Poll_PublishesAgreedFields` | 1 | The telemetry has the agreed fields | Pass |
| VU-42 | Telemetry | `Poll_ReadsOnlyItsOwnDevice` | 1 | The unit reads only VentilationUnit input | Pass |
| VU-43 | Telemetry | `TelemetryAfterCommand_RepeatsLastSampleWithItsOwnTimestamp` | 1 | Telemetry after a command repeats the last sample with its own timestamp | Pass |
| VU-44 | Telemetry | `TelemetryAfterAirQualityChange_RepeatsLastSampleWithItsOwnTimestamp` | 1 | Telemetry after an air-quality change repeats the last sample with its own timestamp | Pass |
| VU-45 | Failure handling | `ThrowingResultSubscriber_StillPublishesTelemetryAndKeepsErrorVisible` | 1 | A failing result subscriber does not stop the telemetry, and the error stays visible | Pass |
| VU-46 | Failure handling | `ThrowingResultSubscriber_RejectedCommand_PublishesNoTelemetryButKeepsErrorVisible` | 1 | A failing result subscriber on a rejected command publishes no telemetry and keeps the error visible | Pass |
| VU-47 | Failure handling | `ThrowingTelemetrySubscriber_StillPublishesResultAndKeepsErrorVisible` | 1 | A failing telemetry subscriber does not stop the result, and the error stays visible | Pass |
| VU-48 | Threads | `CommandsAndAirQuality_FromSeveralThreads_KeepStateConsistent` | 1 | Commands and air-quality readings from several threads keep the state consistent | Pass |
| VU-49 | Shutdown | `Dispose_StopsCommandsAndAirQualityReachingTheUnit` | 1 | After Dispose, no later commands or air-quality messages reach the unit | Pass |
| VU-50 | Startup | `Constructor_NullDependencies_Throw` | 1 | A missing input source or bus is rejected at construction | Pass |

## Checked in other test classes

These design checks need more than the unit, so they are covered in the integration tests. They are part of the full run, not the filtered run above.

| Check | Test |
|---|---|
| Automatic follows the air-quality fixture: 30, then 80, then 30 | `PrototypeIntegrationTests.Ventilation_AutomaticFollowsTheShippedAirQualityFile` |
| Air-quality telemetry drives the existing Automatic strategy | `AirQualityVentilationTests.AirQualityTelemetryDrivesExistingAutomaticVentilationStrategy` |
| The controller rejects a speed of 150 | `PrototypeIntegrationTests.RejectedRequests_ReadOnlySensorUnknownDeviceUnsupportedActionAndBadSpeed` |
| Command round trip through a real VentilationUnit, each step under 100 ms | `MessageBusTimingTests.CommandRoundTrip_ThroughRealVentilationUnit_ReturnsResultAndTelemetryQuickly` |

## Not covered by these results

- Dashboard command feedback. The current console includes ventilation controls; this run covered backend behavior rather than WPF interactions.
- The Test Plan Sampler cases for the Sprint 2 demonstration.
