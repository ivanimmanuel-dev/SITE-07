# T33 — FireSuppression tests and behavior notes

Run `dotnet test FiveStack.slnx --configuration Release`. FireSuppressionTests covers arming, confirmed activation, cancellation with no published command, invalid state/action/payload requests, target isolation, subscription disposal, 19/20% boundaries, fault/offline recovery, terminal Activated state and new-instance restart.

These are automated module/controller tests. The component implementation and peer review are merged. The actual WPF confirmation-dialog checks remain pending under T33.

The throwing-result-subscriber regression covers both Arm and Activate. It verifies the accepted correlated result, updated telemetry and device state, and propagation of the original subscriber exception.

Validation: .NET SDK 10.0.403, Release suite: 224 passed, 0 failed, 0 skipped. Saved TRX evidence is in [fire-suppression-results.trx](fire-suppression-results.trx).
