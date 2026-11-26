# Sprint 1 — Controller, Generator and Lighting

Owner: Mauricio Ardon Hernandez
Status: Sprint 1 component implementation and peer review are merged. The controller now implements `IController`, which the WPF operator console uses (see [MainDashboard](main-dashboard.md)).

## Scope

This contribution adds:
- BackupGenerator.
- EmergencyLighting.
- An initial SCADAController.
- Device unit tests and controller/CSV integration tests.

It uses the existing messaging, device and input contracts without
modifying their interfaces.

Related tasks: T03, T08, T11, T12, T22, T26, T30 and T42.
The lifecycle section below lists the remaining integration work.

## Shared contracts and responsibilities — T03

The implementation uses:
- IMessageBus and the four existing message types.
- IMonitoredDevice.
- IControllableDevice.
- IInputSource and InputSample.

The application must supply the same MessageBus instance to the
controller and participating devices.

MainDashboard displays information and submits requests.
SCADAController coordinates polling and command submission.
Devices read their own samples and evaluate local alarm conditions.
SimulationDataReader manages CSV validation and independent cursors.
AlarmManager is responsible for retained alarm lifecycle.
DataLogger is responsible for SQLite persistence.

AlarmManager, DataLogger and MainDashboard are not implemented
by this contribution.

The existing messages are:
- TelemetryRecord.
- ControlCommand.
- CommandResult.
- AlarmEvent.

CommandResult preserves the originating CommandId.

## BackupGenerator design — T11 / T22

Initial control state: Stopped.

Supported actions:
- Start changes the control state to Running.
- Stop changes the control state to Stopped.
- Repeating a supported action is accepted.
- Start and Stop require a null payload.

Input:
SimulationData/BackupGenerator.csv

Fuel is a percentage from 0 to 100.
A valid reading below 20 produces LocalAlarmState.Alarm.
A reading of exactly 20 is Normal.

Fuel readings do not overwrite the Running or Stopped setting.

Commands are rejected before the first sample and while input is
Offline or Fault. Unsupported actions and payloads are rejected.

Rejected commands preserve the control setting.

## EmergencyLighting design — T12 / T42

Initial control state: Off.

Supported actions:
- On changes the control state to On.
- Off changes the control state to Off.
- Repeating a supported action is accepted.
- On and Off require a null payload.

Input:
SimulationData/EmergencyLighting.csv

Battery is a percentage from 0 to 100.
A valid reading below 20 produces LocalAlarmState.Alarm.
A reading of exactly 20 is Normal.

Battery readings do not overwrite the On or Off setting.

Unavailable input and invalid commands are handled using the same
rules as BackupGenerator.

## Device message flow

1. Poll reads one sample through IInputSource.
2. The device validates the sample and evaluates its local alarm.
3. The device publishes TelemetryRecord.
4. A matching ControlCommand is validated by the target device.
5. The device publishes a correlated CommandResult.
6. An accepted action also publishes updated telemetry.

Commands for other device IDs are ignored.

Unavailable samples publish a null current value and Unknown local
alarm state. The last valid value and timestamp remain available
through the monitoring interface.

Dispose releases the device's command subscription.

## Initial controller design — T08 / T26

SCADAController receives the shared bus and registered devices.

It:
- Rejects duplicate device registrations.
- Polls registered devices through PollOnce.
- Stores their latest telemetry.
- Publishes commands through SendCommand.
- Returns correlated rejections for unknown and read-only targets.
- Exposes TelemetryReceived and CommandCompleted events.

Registered controllable devices validate supported actions,
payloads and current availability.

All controllable devices attached to this bus must be registered
with the controller.

Callbacks execute on the publishing thread. WPF integration must
dispatch presentation updates to the UI thread.

The application owns the devices, input source and bus.
Controller disposal releases only its own subscriptions.

## Validation

Automated test files:
- BackupGeneratorTests.cs.
- EmergencyLightingTests.cs.
- SCADAControllerTests.cs.
- DeviceCsvIntegrationTests.cs.

Coverage includes:
- Initial settings and valid state changes.
- Repeated commands and explained rejections.
- CommandId correlation and target isolation.
- Alarm threshold boundaries and invalid readings.
- Preservation of last valid readings.
- Subscription disposal.
- CSV looping, missing-file recovery and malformed-row recovery.

Run from the solution directory:

dotnet test FiveStack.slnx

Test results from the initial controller work are recorded below and in [the controller report](../testing/scada-controller-results.md).

## Integration status

PrototypeHost connects all nine devices, the shared bus, reader, AlarmManager and controller. PollingLoop provides the terminal prototype's scheduled polling, and the combined flow has been checked on Windows.

Follow-up work completed in Sprint 2:

- The WPF operator console connects all nine devices through `IController` and `IAlarmActions`.
- SQLite logging is integrated; a write failure pauses scanning and commands until Retry logging succeeds.
- Closing stops scanning, finishes pending writes and keeps the window open if messages are still unsaved.

## Setup and usage

### Requirements

- .NET SDK 10.
- Run commands from the directory containing FiveStack.slnx.
- Component tests can run on macOS. The WPF dashboard requires Windows.

### Build and test

```bash
dotnet restore FiveStack.slnx
dotnet build FiveStack.slnx
dotnet test FiveStack.slnx
```

### Input files

The generator and lighting use:

- SimulationData/BackupGenerator.csv
- SimulationData/EmergencyLighting.csv

Both files use this header:

```csv
DeviceId,Value,Unit,Status
```

Example generator row:

```csv
BackupGenerator,75,%,Online
```

Example lighting row:

```csv
EmergencyLighting,90,%,Online
```

Online values must be finite percentages between 0 and 100.
Status can be Online, Offline or Fault.

### Connecting the components

Create one MessageBus and one SimulationDataReader. Pass both
instances to BackupGenerator and EmergencyLighting.

Pass the same bus and the devices to SCADAController.
Subscribe to controller events before calling PollOnce.

The reader accepts an explicit directory path. Its default is
SimulationData under AppContext.BaseDirectory.

Example composition:

```csharp
using var bus = new MessageBus();
using var input = new SimulationDataReader(simulationDirectory);
using var generator = new BackupGenerator(input, bus);
using var lighting = new EmergencyLighting(input, bus);

using var controller = new SCADAController(
    bus,
    new IMonitoredDevice[] { generator, lighting });

controller.PollOnce();
controller.SendCommand(BackupGenerator.Id, "Start");
controller.SendCommand(EmergencyLighting.Id, "On");
```

The example requires the FiveStack.Controllers, FiveStack.Devices,
FiveStack.Messaging and FiveStack.Simulation namespaces.
simulationDirectory must point to the folder containing the CSV files.

PollOnce reads one sample per registered device. It does not start
a timer. PollingLoop schedules the terminal prototype; the WPF console runs its own one-second scan timer.

### Test results

The local run before the initial PR submission completed with:
- 211 tests passed.
- 0 failed or skipped.
- 7 MSTest analyzer warnings.
- macOS ARM64 with .NET SDK 10.0.403.

This includes 48 added cases covering the two devices, the initial
controller flow and CSV integration.

These results cover component and integration tests, not a complete
Windows dashboard demonstration.

## T08 — Proposed full controller lifecycle

Status: Planned full application lifecycle; not implemented yet.
The current controller implements only the initial device flow.
The lifecycle below is planned, not implemented or tested yet.

### Responsibilities and connections

MainDashboard submits requests to the controller and displays its
view state. It does not access device classes or SQLite directly.

The application startup path will use SCADAController to coordinate:
- One shared MessageBus.
- SimulationDataReader.
- Nine registered devices.
- AlarmManager.
- DataLogger.
- Dashboard update subscriptions.

The controller receives telemetry, command results and alarm events.
Device commands and results use the existing shared message types.

WPF updates must be dispatched to the UI thread. Polling, input
access and database writes must run outside that thread.

The current TelemetryReceived and CommandCompleted events support
the initial flow. The final IController/view-state contract and
lifecycle operations must be agreed with the dashboard owner before
implementation. Existing shared device interfaces remain unchanged.

### Proposed controller states

| State | Meaning |
|---|---|
| Created | Controller exists; startup has not completed. |
| Starting | Services, storage, devices and subscribers are being prepared. |
| Running | Polling and valid operator requests are enabled. |
| LoggingFault | Polling and new control requests are paused; pending messages are retained. |
| Stopping | New work is blocked while deliveries and writes finish. |
| Stopped | Resources have been released. |
| StartupFailed | Startup could not finish; polling remains disabled. |

These are proposed application lifecycle states. They are not
currently exposed as an enum or property by SCADAController.

### Startup sequence

1. Enter Starting and keep operator actions disabled.
2. Create the shared bus and input reader.
3. Initialize SQLite storage and attach DataLogger to all four
   message types before any application messages are published.
4. Create and register all nine devices with the shared services.
5. Attach AlarmManager and controller/dashboard subscriptions.
6. Apply the documented initial settings:
   door Locked, ventilation Manual at 30%, generator Stopped,
   lighting Off, suppression Disarmed and alarms Normal.
7. Start a non-overlapping one-second polling cycle.
8. Enter Running and enable controls only for valid Online targets.

If required storage or service initialization fails, show the
problem and do not start polling. Release resources already created.

Individual CSV failures produce device-specific Fault telemetry;
they do not prevent the other devices from being polled.

### Polling and command routing

Each polling cycle reads one sample per registered device.
Cycles must not overlap.

The controller validates target identity and whether the target
supports control. The target device validates its supported action,
payload and current availability before changing its setting.

Each request receives a result with the originating CommandId.
Unknown targets and read-only targets receive explained rejections.
Commands must affect only the matching device.

The controller preserves last valid readings and sample times for
stale display. Current availability and local alarm status remain
separate from those retained values.

### Logging failure and recovery

DataLogger reports write failures through its status callback,
avoiding a message-logging feedback loop.

On a write failure:
- Enter LoggingFault.
- Pause polling and new control requests.
- Preserve pending messages in memory.
- Show the logging fault and a Retry logging action.

Retry saves pending messages using their original MessageIds.
Resume Running only after all pending messages are stored.
Repeated writes of the same MessageId must not create duplicates.

### Shutdown sequence

1. Enter Stopping and disable new control requests.
2. Stop scheduling polls and wait for the current poll to finish.
3. Keep message subscribers available while in-progress deliveries
   and any resulting messages finish.
4. Finish pending database writes.
5. Release device and service subscriptions.
6. Close input files, database resources and the bus.
7. Enter Stopped and allow the window to close.

If pending writes cannot finish, keep the application open, report
the logging fault and offer Retry logging. Do not discard messages.
After recovery, complete the shutdown sequence before exiting.

Controller.Dispose currently removes only controller subscriptions.
It does not implement this complete shutdown sequence.

### Planned lifecycle test cases

The cases below are planned. They are not included in the
211-test execution result already recorded.

| ID | Scenario | Expected result |
|---|---|---|
| CT-L01 | Start with valid files and writable storage | Nine devices are registered with the specified initial settings. |
| CT-L02 | Observe the first polling cycle | Logger and required subscribers are attached before the first message. |
| CT-L03 | A polling cycle takes longer than one second | No second cycle runs concurrently. |
| CT-L04 | One device file is missing | That device reports Fault; the other devices continue updating. |
| CT-L05 | Send a valid command to one device | Only that target changes; its result retains the CommandId. |
| CT-L06 | Send an unknown, read-only, unsupported or invalid request | An explained rejection is returned without changing device settings. |
| CT-L07 | Force a database write failure | Polling and new requests pause; pending messages are retained. |
| CT-L08 | Restore storage and retry | Pending IDs are saved once; operation resumes after the queue is empty. |
| CT-L09 | Close during a poll or message delivery | Current work and resulting writes finish before resources are released. |
| CT-L10 | Close while failed writes are pending | The window stays open for retry and messages are preserved. |
| CT-L11 | Restart after settings changed | CSV cursors and control settings reset; previous SQLite records remain. |
| CT-L12 | Required service initialization fails | Polling never starts and partially created resources are released. |
| CT-L13 | Receive an update from a worker thread | WPF presentation changes occur on the UI thread. |

Existing controller and CSV tests cover portions of CT-L04,
CT-L05 and CT-L06. Full lifecycle and Windows HMI verification
remain pending.