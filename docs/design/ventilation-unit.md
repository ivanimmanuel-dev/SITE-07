# VentilationUnit design

VentilationUnit monitors its fan health and controls ventilation speed and mode. The operator can set a manual speed, or switch to Automatic so the speed follows air quality.

It uses the Strategy pattern for the two modes, so a mode can change without touching the rest of the device.

## Reading and alarm

Read `SimulationData/VentilationUnit.csv` through IInputSource, supplied by SimulationDataReader. Example rows:

```csv
DeviceId,Value,Unit,Status
VentilationUnit,100,%,Online
VentilationUnit,19,%,Online
```

The reading is fan health, 0 to 100 percent. At 20 or above the local alarm is Normal, and below 20 it is Alarm. Offline, Fault or invalid input gives Unknown and a source fault. Keep the last valid reading and timestamp so the HMI can mark it stale.

The reading and the control setting are separate. The next CSV row never changes the mode or speed.

## Settings

The unit starts in Manual mode at 30 percent, and a restart returns it to that. Both values are published as its ControlState.

| Mode | Speed |
|---|---|
| Manual | Whole number from 0 to 100, set by the operator |
| Automatic | 30 percent when air quality is 1000 ppm or below, 80 percent above 1000 ppm |

## Strategies

IVentilationStrategy chooses the speed for the current mode:

- ManualVentilationStrategy keeps the speed the operator last set.
- AutomaticVentilationStrategy picks 30 or 80 percent from the latest valid air-quality reading.

VentilationUnit holds the current strategy and swaps it when the mode changes. Switching from Automatic to Manual keeps the current speed until the operator sets a new one.

## Commands

VentilationUnit receives ControlCommand messages from the bus. The bus routes by message type only, so it ignores any command whose DeviceId is not VentilationUnit.

| Action | Payload | Accepted when |
|---|---|---|
| SetSpeed | Whole number, 0 to 100 | Unit is Online and in Manual mode |
| SetMode | Manual or Automatic | Unit is Online; Automatic also needs valid air-quality input |

The unit checks the target, action, payload and its own state, and always replies with a CommandResult carrying the same CommandId, target and action. A rejection includes a reason and leaves the mode and speed unchanged. These are rejected:

- Unknown action, or a payload of the wrong type.
- A speed below 0, above 100 or not a whole number, such as 45.5.
- SetSpeed while in Automatic mode.
- Automatic mode when there is no valid air-quality reading.
- Any request while the unit is Offline or Fault.

Setting the same mode or speed again is accepted. After an accepted command the unit publishes updated telemetry.

## Automatic mode

VentilationUnit subscribes to TelemetryRecord and keeps the latest one from AirQualitySensor. A reading is valid only when OperatingStatus is Online, the unit is ppm, and Value is not null, finite and 0 or above. NaN, infinity, a negative value or any other unit makes it invalid, even if the status says Online.

- Entering Automatic needs a valid reading, then the speed is chosen at once.
- A new valid reading re-evaluates the speed on the same message. If the speed changes, it publishes telemetry.
- If the input stops being valid, the speed holds and the control state shows Input unavailable. Manual mode is not affected.
- When a valid reading returns, Input unavailable clears and the speed follows the reading again.

A handler that publishes telemetry while the bus is delivering a message relies on the bus working from a snapshot of its subscribers.

## Interface

VentilationUnit implements IControllableDevice and its monitoring contract. It uses IInputSource for fan health and IMessageBus to publish telemetry and results and to subscribe to commands and air-quality telemetry. It releases its subscriptions at shutdown. It never uses WPF controls or SQLite directly.

Each cycle it publishes one TelemetryRecord with Source and DeviceId set to VentilationUnit, fan health as the value, unit %, the operating status, the local alarm and the control state. ControlState is a string such as `Manual 45%`, `Automatic 80%` or `Automatic 80%, Input unavailable`. The shared interfaces and message records are implemented.

## Tests to run

| Check | Expected result |
|---|---|
| Start up | Manual at 30 percent |
| Set manual speed 0 and 100 | Both accepted |
| Set speed -1, 101 and 45.5 | Each rejected; last accepted speed stays |
| Send a text or empty payload | Rejected; setting unchanged |
| Send an unknown action | Rejected with the same CommandId |
| Send a command for another device | Ignored, no result published |
| Select Automatic with 1000, then 1001 ppm | Speed 30, then 80 |
| Select Automatic with no valid air-quality reading | Rejected; mode and speed unchanged |
| Select Automatic with an Online reading that is NaN, infinity, negative or not in ppm | Each rejected; mode and speed unchanged |
| An invalid reading (NaN, infinity, negative or wrong unit) arrives while Automatic is at 80 | Speed stays 80 with Input unavailable |
| A valid reading follows that invalid one | Input unavailable clears and the speed follows the reading |
| Reading of exactly 0 ppm | Valid; speed 30 |
| Set speed while in Automatic | Rejected; speed unchanged |
| Switch Automatic at 80 to Manual, set 45 | Manual shown, speed 45 |
| Switch to Manual without setting a speed | Speed keeps its current value |
| Air quality goes Fault while Automatic is at 80 | Speed stays 80 with Input unavailable |
| Valid 900 ppm arrives after that | Input unavailable clears and speed becomes 30 |
| Air quality goes Offline while in Manual | Manual speed and mode unchanged |
| Fan health 20 then 19 | Normal then Alarm |
| Offline or Fault fan input | Unknown alarm and every request rejected |
| Read another fan-health row after a command | Mode and speed preserved |
| Repeat the same speed or mode | Accepted |
| Accepted command | Result and updated telemetry both published |
| Dispose the unit | No later commands or air-quality messages reach it |

The target-isolation and HMI feedback checks also need SCADAController and MainDashboard.

This covers T23 and prepares T48 and T56. Main SRS references are REQ-FUN-008 to 010, 016, 018, 024 and REQ-NFR-002, REQ-INT-002 and 003.
