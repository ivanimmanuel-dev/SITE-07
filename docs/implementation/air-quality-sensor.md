# AirQualitySensor

Poll reads AirQualitySensor.csv through IInputSource and publishes source/identity, ppm reading, UTC sample time, status and local alarm. Finite nonnegative values at or below 1000 ppm are Normal; above 1000 is Alarm. Invalid identity/unit/value is Fault; unavailable input reports Unknown and retains the last valid reading/time for stale display. Later valid input recovers. It is read-only. AlarmManager owns retained alarms.

Run `dotnet test FiveStack.slnx --configuration Release`. AirQualitySensorTests covers thresholds and invalid/unavailable input; AirQualityVentilationTests verifies the real CSV-to-ventilation bus integration. The operator console displays its reading, availability and retained source alarms.

Recorded validation: November 8, 2026, .NET SDK 10.0.403; 224 suite cases passed with none failed or skipped. The [full-suite TRX](../testing/release-suite-2026-11-08.trx) includes these component tests.
