# T33 — FireSuppression tests and behavior notes

Run `dotnet test FiveStack.slnx --configuration Release`. FireSuppressionTests covers arming, confirmed activation, cancellation with no published command, invalid state/action/payload requests, target isolation, subscription disposal, 19/20% boundaries, fault/offline recovery, terminal Activated state and new-instance restart.

These are automated module/controller tests. The WPF dialog is not present; manual dialog checks and teammate review remain pending. The implementation is in the T27 PR; merge that dependency first.
