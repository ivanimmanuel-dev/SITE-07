# MessageBus test results

Automated results for T31. Generated from a `dotnet test` run, so the Actual column is the real outcome.

| Item | Value |
|---|---|
| Code tested | commit `4dba951` |
| Date | 2026-11-09 |
| Environment | Windows 11, .NET SDK 10.0.401 |
| Command | `dotnet test FiveStack.slnx --filter "FullyQualifiedName~MessageBus"` |
| Result | 30 of 30 passed |

## Test cases

| ID | Group | Test | Expected | Actual | Requirement |
|---|---|---|---|---|---|
| MB-01 | Delivery | `Publish_Telemetry_ReachesSubscriberOnce` | A telemetry subscriber receives the same message once | Pass | REQ-FUN-005 |
| MB-02 | Delivery | `Publish_Command_ReachesSubscriberOnce` | A command subscriber receives the same message once | Pass | REQ-FUN-005 |
| MB-03 | Delivery | `Publish_CommandResult_ReachesSubscriberOnce` | A result subscriber receives the same message once | Pass | REQ-FUN-005 |
| MB-04 | Delivery | `Publish_AlarmEvent_ReachesSubscriberOnce` | An alarm-event subscriber receives the same message once | Pass | REQ-FUN-005 |
| MB-05 | Delivery | `Publish_ThreeSubscribers_EachCalledOnce` | Three subscribers to one type are each called once | Pass | REQ-FUN-005 |
| MB-06 | Delivery | `Publish_Twice_EachSubscriberCalledTwice` | Two publications reach each subscriber twice in total | Pass | REQ-FUN-005 |
| MB-07 | Delivery | `Publish_CallsSubscribersInSubscribeOrder` | Subscribers are called in the order they subscribed | Pass | Design: Behaviour |
| MB-08 | Delivery | `Publish_OnlyReachesSubscribersOfThatType` | Subscribers of other message types receive nothing | Pass | T25: keep unrelated types separate |
| MB-09 | Delivery | `Publish_WithNoSubscribers_DoesNothing` | Publishing with no subscribers raises no error | Pass | Design: Behaviour |
| MB-10 | Delivery | `Publish_InsideHandler_BothPublicationsDeliveredOnceInOrder` | A handler that publishes during delivery: both publications reach their subscribers once, in order | Pass | Design: nested publish |
| MB-11 | Delivery | `Publish_HandlerThrows_OthersStillCalledAndAggregateExceptionThrown` | Other handlers still run; Publish then throws an AggregateException | Pass | Design: handler failure |
| MB-12 | Delivery | `NullMessageOrHandler_ThrowsArgumentNullException` | A null message or handler throws ArgumentNullException | Pass | Design: Behaviour |
| MB-13 | Unsubscribe | `Unsubscribe_StopsLaterMessages_OthersStillReceive` | A disposed handle receives no later messages; other subscribers still do | Pass | REQ-FUN-005 |
| MB-14 | Unsubscribe | `Unsubscribe_Twice_DoesNothing` | Disposing a handle twice is harmless | Pass | Design: Behaviour |
| MB-15 | Unsubscribe | `Subscribe_SameHandlerTwice_CalledTwiceUntilOneHandleDisposed` | The same handler subscribed twice is called twice; disposing one handle leaves the other | Pass | Design: Behaviour |
| MB-16 | Unsubscribe | `Unsubscribe_InsideHandler_GetsNothingLater` | A handler that unsubscribes itself gets nothing later | Pass | REQ-FUN-005 |
| MB-17 | Unsubscribe | `Subscribe_InsideHandler_NewHandlerStartsNextPublication` | A handler added during delivery misses that publication and receives the next | Pass | Design: Behaviour |
| MB-18 | Shared instance | `TwoModulesGivenSameBus_MessageFromOneReachesTheOther` | Two modules given the same bus: a message from one reaches the other | Pass | REQ-FUN-005, T25 |
| MB-19 | Threads | `Publish_FromSeveralThreads_NoLostOrDoubledDeliveries` | Concurrent publishers: no lost or doubled deliveries | Pass | REQ-NFR-009 |
| MB-20 | Threads | `SubscribeAndUnsubscribe_WhilePublishing_DoesNotBreakDelivery` | Subscribing and unsubscribing while publishing does not break delivery | Pass | REQ-NFR-009 |
| MB-21 | Shutdown | `DisposedBus_PublishOrSubscribe_ThrowsObjectDisposedException` | After Dispose, Publish and Subscribe throw ObjectDisposedException | Pass | REQ-FUN-023 |
| MB-22 | Shutdown | `DisposedBus_DisposingOldHandle_DoesNotThrow` | Disposing an old handle after the bus is disposed does not throw | Pass | REQ-FUN-023 |
| MB-23 | Shutdown | `Dispose_WaitsForDeliveryInProgress` | Dispose waits until a running delivery finishes | Pass | REQ-FUN-023 |
| MB-24 | Shutdown | `Dispose_InProgressDeliveryCanStillPublish_NewPublicationsRejected` | A delivery in progress can still publish while closing; new outside publications are refused | Pass | REQ-FUN-023 |
| MB-25 | Shutdown | `Dispose_FromInsideHandler_DoesNotDeadlock` | A handler that disposes the bus does not deadlock | Pass | REQ-FUN-023 |
| MB-26 | Shutdown | `Dispose_FromInsideHandler_LaterHandlersCanStillPublishToSubscribers` | After a handler disposes the bus, later handlers can still publish to subscribers | Pass | REQ-FUN-023 |
| MB-27 | Shutdown | `DeliveringOnOneBus_DoesNotLetPublishToAnotherDisposedBusThrough` | Delivery on one bus does not let a publish through to a different disposed bus | Pass | REQ-FUN-023 |
| MB-28 | Timing | `NineDeviceCycle_WithFourSubscribers_DeliversEachUpdateWellInsideTwoSeconds` | A 9-device cycle with 4 subscribers is delivered once each, in under 100 ms | Pass | REQ-NFR-003 |
| MB-29 | Timing | `NineDevicesPublishingConcurrently_AllUpdatesDeliveredQuickly` | 9 threads x 500 updates x 4 subscribers all delivered in under 2 s | Pass | REQ-NFR-003 |
| MB-30 | Timing | `CommandRoundTrip_ThroughRealVentilationUnit_ReturnsResultAndTelemetryQuickly` | Command to result and updated telemetry through a real VentilationUnit, each under 100 ms | Pass | REQ-NFR-003 |

## Measured timings (REQ-NFR-003)

REQ-NFR-003 asks for each telemetry update and command outcome to appear in the HMI within two seconds, with measured timings. These are the MessageBus's share of that budget, from three runs of the timing tests (MB-28 to MB-30) on the environment above. The ranges are the lowest and highest value over the three runs.

| Measurement | Samples | Mean | 99th percentile | Maximum |
|---|---|---|---|---|
| One publish, 9 devices with 4 subscribers | 9,000 | 0.0003 to 0.0004 ms | 0.0014 to 0.0017 ms | 0.059 to 0.071 ms |
| One full 9-device polling cycle | 1,000 | 0.0031 to 0.0042 ms | 0.0097 to 0.0122 ms | 0.111 to 0.114 ms |
| Command to CommandResult, real VentilationUnit | 1,000 | 0.0014 to 0.0016 ms | 0.0069 to 0.0071 ms | 0.012 to 0.065 ms |
| Command to updated telemetry, real VentilationUnit | 1,000 | 0.0017 to 0.0019 ms | 0.0073 to 0.0078 ms | 0.012 to 0.067 ms |

| Measurement | Result |
|---|---|
| 9 threads publishing 500 updates each to 4 subscribers (18,000 deliveries) | 5.75 to 6.42 ms in total |

The bus takes well under a millisecond, about 0.006 percent of the two-second budget for a full cycle. The test limits (100 ms per cycle, 2 s for the concurrent run) are deliberately generous so a slow build machine does not fail them.

The full requirement still needs an end-to-end measurement. These numbers stop at the bus subscribers. SCADAController's hand-off to the WPF UI thread and MainDashboard's rendering are not included, and need to be timed once the dashboard exists.

## Not covered by these results

- Integration with SCADAController startup and shutdown order (REQ-FUN-022 and 023), which needs the full application.
- Peer review of this document and of the tests.
