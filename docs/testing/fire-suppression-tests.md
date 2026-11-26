# FireSuppression tests

Run `dotnet test FiveStack.slnx --configuration Release`. FireSuppressionTests covers arming, confirmed activation, cancellation with no published command, invalid state/action/payload requests, target isolation, subscription disposal, 19/20% boundaries, fault/offline recovery, terminal Activated state and new-instance restart.

The confirmation callback is tested at the controller boundary. Check the actual WPF dialog separately: Arm, cancel Activate and verify the state stays Armed, then confirm Activate and verify Activated.

The throwing-result-subscriber regression covers both Arm and Activate. It verifies the accepted correlated result, updated telemetry and device state, and propagation of the original subscriber exception.

Recorded validation: November 9, 2026, .NET SDK 10.0.403; 224 suite cases passed with none failed or skipped. The [full-suite TRX](release-suite-2026-11-09.trx) includes these component tests.
