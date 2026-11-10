# T37 — AirQualitySensor implementation

Poll reads AirQualitySensor.csv through IInputSource and publishes source/identity, ppm reading, UTC sample time, status and local alarm. Finite nonnegative values at or below 1000 ppm are Normal; above 1000 is Alarm. Invalid identity/unit/value is Fault; unavailable input reports Unknown and retains the last valid reading/time for stale display. Later valid input recovers. It is read-only. AlarmManager owns retained alarms.

Run `dotnet test FiveStack.slnx --configuration Release`. AirQualitySensorTests covers thresholds and invalid/unavailable input; AirQualityVentilationTests verifies the real CSV-to-ventilation bus integration. The component implementation and review are merged. WPF display integration remains pending.

Validation: .NET SDK 10.0.403, Release suite: 224 passed, 0 failed, 0 skipped. Saved TRX evidence is in [air-quality-sensor-results.trx](../testing/air-quality-sensor-results.trx).
