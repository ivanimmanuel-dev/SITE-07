# FireSuppression

FireSuppression reports suppressant level and accepts Arm and Activate commands. The simulated agent level is independent of the control state.

## Input and state

Read `SimulationData/FireSuppression.csv` through `IInputSource`. Agent level is a finite percentage from 0 to 100. Below 20% raises the local alarm; exactly 20% is Normal. Invalid or unavailable input gives an Unknown local alarm and blocks commands.

| State | Available transition |
|---|---|
| Disarmed | Arm changes the state to Armed |
| Armed | Confirmed Activate changes the state to Activated |
| Activated | Remains Activated until the application restarts |

The initial state is Disarmed. Reading another CSV row does not change the setting. Repeating Arm while Armed is accepted; both commands are rejected after activation.

## Confirmation and results

The WPF dialog identifies Fire Suppression and Activate. Cancel is the default action. `FireSuppressionActions.RequestActivation` sends a command only when its confirmation callback returns true; cancellation leaves the device Armed.

The device independently checks its current state and valid Online input before activating. Arm and Activate accept no value payload. Invalid actions, payloads or states produce an explained rejection without changing the setting.

Results carry the original CommandId, target and action. An accepted action also publishes updated telemetry. The device attempts both publications even if a subscriber throws, then reports the delivery failures.

## Test cases

| ID | Check | Expected result |
|---|---|---|
| FS-01 | Arm while Online and Disarmed | Armed; agent level unchanged |
| FS-02 | Confirm activation while Armed | Activation command sent; state Activated |
| FS-03 | Cancel activation while Armed | No activation command; state remains Armed |
| FS-04 | Activate while Disarmed | Rejected; state unchanged |
| FS-05 | Arm after activation | Rejected until restart |
| FS-06 | Activate again | Rejected until restart |
| FS-07 | Agent level 15% while Armed | Local alarm; setting remains Armed |
| FS-08 | Malformed or out-of-range agent input | Fault, no current usable value |
| FS-09 | Restart after activation | Disarmed |

The [test notes](../testing/fire-suppression-tests.md) distinguish automated confirmation-boundary checks from the manual WPF dialog checks.

SRS references: REQ-FUN-013, 016, 018, 024, 025; REQ-USE-004.
