# FireSuppression

Disarmed → Armed → Activated; activation requires Armed and valid Online input. Activated remains until restart. Agent level (0–100%) is independent and alarms below 20%. Invalid/unavailable input reports Unknown and blocks commands. Targeted results carry the original CommandId; accepted actions publish telemetry.

The WPF console calls FireSuppressionActions.RequestActivation with its confirmation dialog. Cancellation sends no command. Arm and Activate carry no value payload; after activation, both controls remain disabled until restart.

Build: `dotnet build FiveStack.slnx --configuration Release`. The focused tests are in FireSuppressionTests.cs.
