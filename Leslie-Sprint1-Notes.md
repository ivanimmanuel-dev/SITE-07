# Leslie Dountio Lontsi — Sprint 1 delivery

## Scope and dependencies

Board: CC_CSCN72030_SEC2_GROUP7 / FiveStack Project Board, filtered to Leslie.
The seven Sprint 1 cards include an already completed card. Open work inspected:
T02, T14, T17, T27, T33 and T37. DataLogger message-receiver implementation
(T45) and AirQualitySensor testing/documentation/review (T46) are Sprint 2.

This branch is stacked on PR #22 (`mauricio/sprint1-devices-controller`,
f1579fe), which supplies the proposed shared device interfaces, controller,
message bus, input reader and ventilation strategy. It also depends transitively
on PRs #21, #20, #18, #15 and #2. Do not merge before those dependencies and
the T03/T04 interface review are ready. No teammate branch was modified.

## Implemented components (T27, T37)

`FireSuppression(IInputSource, IMessageBus)` implements `IControllableDevice`.
It starts Disarmed; Arm changes it to Armed; Activate is accepted only while
Armed and Online with a valid sample. Activated is terminal for that instance;
application restart constructs a fresh Disarmed instance. Repeated Arm while
Armed is accepted. Further Arm or Activate after activation is rejected.
Commands for other devices are ignored; all targeted requests receive correlated
results with a rejection reason or updated state. Accepted actions publish
telemetry. Dispose removes its command subscription; the composition root owns
the shared input and bus.

`FireSuppressionActions(SCADAController)` is the HMI integration boundary.
Call `Arm()` for arming, and `RequestActivation(Func<bool>)` with the result of
the named activation-confirmation dialog. Cancellation returns null and sends
no command. Confirmation sends one Activate command. REQ-INT-003 requires no
value payload on Arm/Activate: the device rejects non-null payloads and the
confirmation happens before publication. The dashboard must use this boundary;
the existing console skeleton has no WPF dialog to manually verify yet.

Agent level is independent of control state, accepts finite 0–100 percent,
and alarms strictly below 20 percent. Fault/Offline samples report Unknown,
preserve the last valid value/time for stale display and block commands.

`AirQualitySensor(IInputSource, IMessageBus)` implements `IMonitoredDevice`.
Poll reads its own sample and publishes source, reading, ppm unit, timestamp,
availability and local alarm via the shared bus. Finite nonnegative values at
or below 1000 ppm are Normal; above 1000 is Alarm. Wrong identity/unit, negative,
nonfinite or missing Online values are Fault. Fault/Offline reports Unknown and
keeps the last valid reading/time separately. A later valid sample recovers.
It is read-only; the controller rejects control requests for it. AlarmManager
owns retained alarms; this component publishes current local conditions.

## Setup and repeatable validation (T33)

Windows with .NET SDK 10.0 is required. From a clean checkout of this branch:

```text
dotnet restore FiveStack.slnx
dotnet build FiveStack.slnx --configuration Release --no-restore
dotnet test FiveStack.slnx --configuration Release --no-build
```

The existing reader uses `SimulationData/<DeviceId>.csv` with UTF-8 header
`DeviceId,Value,Unit,Status`. This branch needs no database for device tests.
Instantiate one shared MessageBus and SimulationDataReader, construct devices,
then pass them to SCADAController. PollOnce is invoked by the application's
one-second polling worker. WPF code must dispatch view changes to its UI thread.
Tests use isolated temporary CSV directories and remove them after disposal.

November 8, 2026: .NET SDK 10.0.403, Release build and test suite:
**236 passed, 0 failed, 0 skipped**. Evidence: `evidence/sprint1/leslie-sprint1.trx`.
Seven existing MSTest assertion-style warnings are in teammates' test files.
New automated cases cover confirmation/cancellation, invalid transitions,
terminal activation/restart, agent thresholds, invalid/unavailable input,
command correlation/target isolation/disposal, air-quality boundaries/recovery,
CSV faults/looping and real AirQualitySensor-to-VentilationUnit integration.

## Research and design review (T14, T17)

The AirQualitySensor and DataLogger design notes already merged on master are
included for dependency continuity. AirQualitySensor implementation now uses
the proposed shared signatures supplied by PR #22. Its REQ-FUN-016 threshold,
REQ-INT-001 file contract and REQ-INT-002 telemetry fields were checked against
the SRS. T03/T04 owner acceptance remains a team review step.

DataLogger remains design-only in Sprint 1. Reviewed against REQ-FUN-019–021,
REQ-INT-005 and REQ-NFR-006/009: subscribe before polling; retain every message's
original metadata and complete runtime-type JSON payload; parameterize SQL;
use MessageId as the unique key; serialize writes off the UI thread; keep failed
messages pending; block polling, new actions and close until a successful retry.
SQLite belongs in writable application data, not the repository. The logger
status callback must avoid publishing a recursive logging message. T45 will
implement reception in Sprint 2; no SQLite or logger completion is claimed here.

## Review and integration still required

- PR #2 is fixed and its GitHub Actions build/test passed. Peer approval/merge
  is still pending; do not mark that T02 checklist item complete on that basis.
- A teammate must review this delivery and shared interface decisions.
- The dashboard owner must wire the confirmation callback into its WPF dialog;
  manual UI confirmation/cancellation and the full nine-device application are
  planned integration checks, not executed results.
- Retarget this PR after #22 merges and rerun CI on the resulting master base.
- Board completion/review items have not been marked complete automatically.
