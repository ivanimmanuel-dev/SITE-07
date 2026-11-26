# SCADAController

SCADAController polls the registered devices, retains their latest telemetry and routes operator commands through the shared MessageBus. The WPF dashboard calls it through `IController`; devices handle their own readings, settings and local alarm thresholds.

## Interface

`IController` exposes:

| Member | Purpose |
|---|---|
| `PollOnce()` | Read one sample from each registered device |
| `SendCommand(deviceId, action, payload)` | Submit a command and return its correlation ID |
| `GetLatestTelemetry(deviceId)` | Return the device's latest telemetry, or null before its first reading |
| `TelemetryReceived` | Notify the dashboard of a device update |
| `CommandCompleted` | Notify the dashboard of an accepted or rejected action |

Callbacks run on the publishing thread. The dashboard dispatches presentation updates to the WPF UI thread.

## Registration and messages

Pass the same `IMessageBus` to the controller and all participating devices. The constructor rejects missing or duplicate device IDs. Controllable devices attached to that bus must also be registered with the controller.

`PollOnce` attempts every device even if one device or subscriber fails. It reports collected failures as an `AggregateException` after the cycle. The latest-telemetry lookup stores only records from registered devices.

`SendCommand` creates a `ControlCommand` with a new `CommandId`. Unknown and read-only targets receive correlated rejections. Registered controllable devices validate their supported actions, payloads and availability, then publish the result. An accepted action also publishes updated telemetry. The six control devices ignore commands for other device IDs.

The controller subscribes to telemetry and command results. AlarmManager retains source alarms separately; DataLogger saves all four message types.

## Application startup

The WPF entry point creates:

1. One shared MessageBus and SimulationDataReader.
2. DataLogger and SQLite storage before any device publishes.
3. AlarmManager and all nine devices.
4. SCADAController with the logger guard, then the dashboard.

AirQualitySensor is polled before VentilationUnit so Automatic mode uses the new air-quality reading in that cycle. AlarmSystem is polled last so its summary reflects the other device conditions.

Initial settings are door Locked, ventilation Manual at 30%, generator Stopped, lighting Off, suppression Disarmed and alarms Normal. Controls become available after valid Online input arrives.

The terminal prototype uses `PrototypeHost` to compose the same backend. See the [generator](backup-generator.md) and [lighting](emergency-lighting.md) notes for their device behavior.

## Polling and logging

The WPF window schedules one-second scans on a worker thread. Its reader gate prevents overlapping scans and coordinates Rewind with a scan already in progress. The terminal uses `PollingLoop`.

When `ILoggingGuard.CanOperate` is false, the controller blocks the next poll and rejects new commands before delivering them to devices. An in-progress cycle can finish. DataLogger keeps unsaved messages, and the WPF window holds scanning until Retry logging succeeds.

## Shutdown

Stop producing commands and polls, wait for reader work, then ask DataLogger to finish its writes. If writes cannot finish, the window stays open for retry. On successful close, release controller and device subscriptions, AlarmManager, the reader and the bus.

`SCADAController.Dispose()` releases only the controller's two subscriptions. Startup and shutdown ownership remains with the application; the controller does not own or dispose the devices passed to it.

## Tests

Run from the repository root:

```powershell
dotnet test FiveStack.slnx -c Release --filter "FullyQualifiedName~SCADAControllerTests|FullyQualifiedName~PrototypeIntegrationTests|FullyQualifiedName~LoggerIntegrationTests|FullyQualifiedName~FailureHandlingTests"
```

These cover registration, polling, target isolation, correlated rejections, subscriber failures, nine-device integration and logging pause/recovery. The [Sprint 1 controller report](../testing/scada-controller-results.md) records the earlier component run.

SRS references: REQ-FUN-002, 006, 018–025; REQ-INT-003, 006; REQ-NFR-009.
