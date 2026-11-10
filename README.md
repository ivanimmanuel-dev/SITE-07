# FiveStack — Unit Testing

## Project
FiveStack — CSCN72030 Software Development Life Cycle Project

## T02 — Repository and Build Checks

The solution includes an MSTest project named `FiveStack.Tests` to support automated unit testing.

### Unit Tests
Three tests verify the SRS temperature-alarm boundary: 29 and 30 degrees Celsius are normal; 31 degrees Celsius triggers the alarm. The alarm threshold is strictly above 30 degrees Celsius.

### Verification
- Run `dotnet test FiveStack.slnx --configuration Release` to build and execute the tests.
- All three boundary tests passed locally using .NET SDK 10.0.403.
- GitHub Actions runs restore, Release build and unit tests on pull requests targeting `master` and pushes to `master`.

## T34 — Sprint 1 prototype run notes

The terminal prototype runs one shared MessageBus, the CSV reader, nine devices and the controller. Run it with the .NET 10 SDK:

```
dotnet run --project FiveStack/FiveStack.csproj
```

The CSV files are read from `FiveStack/SimulationData` and copied beside the program when it is built. AlarmManager retains source alarms, and AlarmSystem reports the overall alarm state. AlarmSystem is polled last so the summary includes the current cycle.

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

The same flow is tested automatically in `Sprint1IntegrationTests` and `PollingLoopTests`.

To check alarms, choose 1 twice: the second rows raise source alarms and the summary becomes Active. Choose 12 to acknowledge them, then 13 to see Reset rejected while conditions are active. Choose 1 again to read the normal third rows: the retained alarms become Cleared. Choose 13 to reset them and return to Normal. The alarm list is shown after polling and alarm actions. These are terminal checks; WPF display checks remain separate.
