# T13 — FireSuppression Research and Design

**Project:** FiveStack — SITE-07  
**Component:** FireSuppression  
**Status:** Draft — pending T03 and T04 interface review

## 1. Test Cases

The following test cases define the expected behaviour of FireSuppression.

| Test ID | Test Scenario | Initial State | Input / Action | Expected Result |
|---|---|---|---|---|
| FS-01 | Arm suppression | Online, Disarmed | Arm | Accepted; state changes to Armed and agent level remains visible. |
| FS-02 | Confirm activation | Online, Armed | Activate selected and confirmed | One activation command is sent; state changes to Activated. |
| FS-03 | Cancel activation | Online, Armed | Cancel activation confirmation | No activation command is sent; state remains Armed. |
| FS-04 | Activate while disarmed | Online, Disarmed | Activate request | Request rejected; state remains Disarmed. |
| FS-05 | Arm after activation | Activated | Arm | Request rejected; state remains Activated until restart. |
| FS-06 | Activate after activation | Activated | Activate | Request rejected; state remains Activated until restart. |
| FS-07 | Low agent level | Online, Armed | Valid agent-level reading of 15% | Local alarm is raised; control state remains Armed. |
| FS-08 | Invalid agent reading | Online, Armed | Malformed or out-of-range agent-level reading | Source fault is reported; invalid reading is not accepted as valid telemetry. |
| FS-09 | Application restart | Activated | Restart application | State initializes as Disarmed. |

## 2. Disarmed, Armed and Activated States

### Suppression Control States

| State | Description |
|---|---|
| Disarmed | Initial state. The system can accept an Arm command but cannot activate suppression. |
| Armed | The system is armed and can activate suppression after explicit operator confirmation. Cancelling activation leaves it Armed. |
| Activated | Suppression has been activated. Further Arm or Activate requests are rejected until the application restarts. |

### Agent-Level Reporting

The suppression agent level is a separate percentage reading from 0% to 100%.

- Agent level is displayed independently of the suppression control state.
- A valid reading below 20% triggers a local alarm.
- Changes in agent level do not automatically change the suppression state.
- Invalid readings are reported as source faults rather than accepted as valid telemetry.

## 3. Inputs, Outputs and FireSuppression Interface

### Inputs

| Input | Description |
|---|---|
| Arm command | Requests a transition from Disarmed to Armed. |
| Activate command | Requests activation when the system is Armed and the operator has confirmed the action. |
| Activation confirmation | Explicit operator confirmation required before an activation command is sent. |
| Agent-level reading | Simulated suppression agent percentage from 0% to 100%. |
| Device availability | Online, Offline or Fault condition used to determine whether commands and readings are valid. |

### Outputs

| Output | Description |
|---|---|
| Suppression state | Current Disarmed, Armed or Activated state. |
| Agent level | Latest valid suppression agent percentage. |
| Command result | Accepted or rejected result, with a reason when rejected. |
| Activation event | Reports a confirmed activation. |
| Local alarm | Reports agent level below the 20% threshold. |
| Source fault | Reports invalid or unavailable telemetry. |

### FireSuppression Interface

The FireSuppression component will provide operations to:

- Read the current suppression state and latest valid agent level.
- Receive Arm and Activate requests.
- Validate commands against the current state and device availability.
- Process confirmed activation without allowing accidental activation.
- Process incoming agent-level readings independently of control state.
- Report command results, alarms and source faults through the shared messaging system.

Final C# interface signatures and shared message types will be aligned with T03 and T04.

## 4. Suppression States and Activation-Confirmation Requirements

- FireSuppression starts in Disarmed state.
- A valid Arm command changes Disarmed to Armed.
- Activation is permitted only when the system is Online and Armed.
- The operator must explicitly confirm activation before an activation command is sent.
- Cancelling confirmation sends no activation command and leaves the state Armed.
- An Activate request while Disarmed is rejected without changing state.
- Once Activated, further Arm or Activate requests are rejected.
- Activated remains in effect until application restart, which restores Disarmed.
- Agent-level readings are independent of suppression control state.

## Dependencies

- **T03:** Shared device interfaces and message formats.
- **T04:** MessageBus design and routing.

**Status:** Design draft prepared for team review. Test cases are planned, not executed.

## Sprint 1 implementation follow-up

`FireSuppression(IInputSource, IMessageBus)` implements the proposed
`IControllableDevice` from PR #22. `Poll()` publishes validated condition readings;
the command subscription handles targeted Arm/Activate and returns correlated
results. `FireSuppressionActions` is the dashboard confirmation boundary:
cancellation sends no command; confirmation sends one Activate command with no
value payload, matching REQ-INT-003. Activated remains terminal until a fresh
device instance is constructed at application restart.

Executed automated coverage in `LeslieDeviceTests` and
`LeslieCsvIntegrationTests` includes state rules, cancellation, telemetry,
19/20-percent boundaries, invalid/unavailable input and target isolation.
See `Leslie-Sprint1-Notes.md` for setup and saved results. WPF dialog wiring,
manual GUI checks and peer approval remain integration/review work.
