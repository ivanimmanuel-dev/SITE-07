# T27 — FireSuppression implementation

Disarmed → Armed → Activated; activation requires Armed and valid Online input. Activated remains until restart. Agent level (0–100%) is independent and alarms below 20%. Invalid/unavailable input reports Unknown and blocks commands. Targeted results carry the original CommandId; accepted actions publish telemetry.

The HMI must call FireSuppressionActions.RequestActivation with its confirmation callback. Cancellation sends no command. Arm/Activate carry no value payload. WPF dialog integration remains pending.

Depends on PR #22 and T03/T04 contract approval. Build: `dotnet build FiveStack.slnx --configuration Release`. T33 supplies the focused tests in a separate PR.
