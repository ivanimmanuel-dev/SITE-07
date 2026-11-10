# T27 — FireSuppression implementation

Disarmed → Armed → Activated; activation requires Armed and valid Online input. Activated remains until restart. Agent level (0–100%) is independent and alarms below 20%. Invalid/unavailable input reports Unknown and blocks commands. Targeted results carry the original CommandId; accepted actions publish telemetry.

The HMI must call FireSuppressionActions.RequestActivation with its confirmation callback. Cancellation sends no command. Arm/Activate carry no value payload. WPF dialog integration remains pending.

The implementation and component tests are merged. Build: `dotnet build FiveStack.slnx --configuration Release`. The focused tests are in FireSuppressionTests.cs.
