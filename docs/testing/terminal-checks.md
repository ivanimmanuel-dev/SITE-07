# Terminal checks

Use the terminal prototype to check the shared backend without the WPF console. Run from the repository root with the .NET 10 SDK:

```powershell
dotnet run --project FiveStack -- FiveStack.Tests/Fixtures/SimulationData
```

This selects the short, predictable test fixtures. Leaving off the folder argument uses the 120-sample demonstration files in `FiveStack/SimulationData`, so the sequences below require the explicit fixture path.

## Menu

| Choice | Action |
|---|---|
| 1 | Read the next row for all nine devices once |
| 11 | Poll once per second for ten cycles |
| 9, 10 | Lock or unlock the lab door |
| 2, 3 | Start or stop the generator |
| 4, 5 | Turn emergency lighting on or off |
| 6, 7 | Set ventilation speed to 60% or try an invalid 150% |
| 8 | Try a command on the read-only temperature sensor |
| 12, 13 | Acknowledge retained alarms or request Reset |
| 14 | Show retained sources, conditions, readings and times |
| 15 | Retry logging |
| 16 | Show logging readiness, pending count and error |
| 0 | Save pending messages and exit |

Read once before sending controls. Devices reject requests until valid Online input is available.

## Readings and commands

Across the three fixture rows:

- Temperature is 24, 31, 26 °C, with a local alarm only at 31.
- Pressure is 105, 94, 105 kPa, with a local alarm at 94.
- Air quality is 900, 1001, 900 ppm, with a local alarm at 1001.
- All six controllable devices have percentage readings of 100, 19, 100, with local alarms at 19.

A fourth read loops to the first row with a fresh timestamp. Lock/Unlock, Start/Stop and On/Off change their target's setting without changing the others. Later CSV rows do not overwrite the selected setting. A speed of 150 and a command to TemperatureSensor are rejected with reasons.

## Retained alarms

1. Choose **1** twice. The second rows raise source alarms and the overall state becomes Active.
2. Choose **12** to acknowledge them.
3. Choose **13**. Reset is rejected while conditions remain active.
4. Choose **1** for the normal third rows. Acknowledged alarms become Cleared and remain retained.
5. Choose **13** again. Reset removes them and returns the summary to Normal.

AlarmManager retains source conditions; AlarmSystem is polled last so its summary reflects the current cycle. The alarm list appears after polling and alarm actions.

These flows are covered in `PrototypeIntegrationTests` and `PollingLoopTests`. WPF interactions have separate manual checks.

## Save an execution record

Record the tested commit, command or scenario, expected result, actual result and pass/fail. Keep reviewed summaries and selected TRX evidence in `docs/testing`; put temporary run output in the ignored `TestResults` folder. Existing dated reports describe their recorded builds.
