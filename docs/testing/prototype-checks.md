# Prototype checks

The terminal prototype runs one shared MessageBus, the CSV reader, nine devices and the controller. Run it with the .NET 10 SDK:

```
dotnet run --project FiveStack/FiveStack.csproj
```

These checks use the short Sprint 1 data, now kept in `FiveStack.Tests/Fixtures/SimulationData`. Run them with `dotnet run --project FiveStack -- FiveStack.Tests/Fixtures/SimulationData`; without the argument the prototype reads the two-minute scenario in `FiveStack/SimulationData`. AlarmManager retains source alarms, and AlarmSystem reports the overall alarm state. AlarmSystem is polled last so the summary includes the current cycle.

| Menu choice | What it does |
|---|---|
| 1 | Reads the next row for all nine devices once |
| 11 | Polls once per second for ten seconds |
| 9, 10 | Locks or unlocks the lab door |
| 2, 3 | Starts or stops the generator |
| 4, 5 | Turns emergency lighting on or off |
| 6, 7 | Sets ventilation speed to 60 (accepted) or 150 (rejected) |
| 8 | Sends a command to the read-only temperature sensor (rejected) |
| 12, 13 | Acknowledges retained alarms or resets them once their conditions clear |
| 14 | Shows the retained source alarms, acknowledgement state and recorded values/times |
| 0 | Exits |

Choose 1 or 11 first. A device rejects commands until it has a reading.

Expected first checks: temperature repeats 24, 31, 26 and raises its alarm only at 31. Pressure repeats 105, 94, 105 kPa and alarms at 94. Air quality repeats 900, 1001, 900 ppm and alarms at 1001. The door, ventilation, generator, lighting and suppression health values repeat 100, 19, 100 percent and alarm at 19. Unlock and Lock on the door are each accepted and keep their setting while the health rows repeat.

The same flow is tested automatically in `PrototypeIntegrationTests` and `PollingLoopTests`.

To check alarms, choose 1 twice: the second rows raise source alarms and the summary becomes Active. Choose 12 to acknowledge them, then 13 to see Reset rejected while conditions are active. Choose 1 again to read the normal third rows: the retained alarms become Cleared. Choose 13 to reset them and return to Normal. The alarm list is shown after polling and alarm actions. These are terminal checks; WPF display checks remain separate.

## Saving test results

Run commands from the repository root. Keep reviewed test reports, manual checks and selected TRX evidence in `docs/testing`. Record the tested commit, command or scenario, expected result, actual result and pass/fail. Preserve the date and scope of older reports. Temporary test output belongs in ignored `TestResults` folders.
