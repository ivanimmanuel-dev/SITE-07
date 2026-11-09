# Sprint 1 — Controller, Generator and Lighting

Owner: Mauricio Ardon Hernandez
Status: Implementation prepared for team review.
Shared architecture decisions remain subject to team agreement.

## Scope

This contribution adds:
- BackupGenerator.
- EmergencyLighting.
- An initial SCADAController.
- Device unit tests and controller/CSV integration tests.

It uses the existing messaging, device and input contracts without
modifying their interfaces.

Related tasks: T03, T08, T11, T12, T22, T26, T30 and T42.
This document does not claim that every related task is complete.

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

Record the actual test summary and attach execution evidence
during review. Planned tests must not be reported as executed.

## Remaining integration work

- Agree the shared architecture with the team.
- Connect MainDashboard to the controller.
- Add scheduled polling and application lifecycle coordination.
- Integrate AlarmManager and SQLite logging.
- Add logging-failure pause/retry and safe shutdown.
- Validate the combined application on Windows.
- Complete the Sprint 1 build check and demo rehearsal.

Passing component tests does not establish that the complete
application or Sprint 1 demonstration is ready.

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
a timer. Scheduled polling and dashboard integration remain pending.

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