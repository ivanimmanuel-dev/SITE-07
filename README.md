# SITE-07

SITE-07 is FiveStack's monitoring and control application for a simulated research facility. Its WPF operator console brings nine devices, equipment controls and retained alarms onto one screen. A shared MessageBus connects the SCADA modules, and DataLogger records readings, commands, results and alarm changes in SQLite.

![SITE-07 operator console](docs/design/console-temperature-alarm.png)

## Build and run

Use Windows and the **.NET 10 SDK**. From the repository root:

```powershell
dotnet build FiveStack.slnx -c Release
dotnet run --project FiveStack.wpf -c Release --no-build
```

Press **Run** to read all nine devices once per second. **Hold** pauses scanning, **Step** reads one sample from each device, and **Rewind** returns the input files to their first row. Rewind keeps equipment settings and retained alarms; restarting the application restores the initial settings.

Each device row shows its reading, availability, condition and setting. Use the named buttons to operate the six controllable devices. Temperature, pressure and air quality are read-only. Fire suppression must be armed before activation, and activation requires confirmation.

An unavailable device keeps its last valid reading and time in grey. Faults show a short cause; hover over the condition for the file path and details. Active reading alarms flash until acknowledged; recovered conditions use an amber frame. Acknowledge records that the operator has seen the alarm; Reset removes it after its condition has recovered. Reset also requires acknowledgement and valid Online readings from all nine devices.

SQLite is created automatically at:

```text
%LOCALAPPDATA%\FiveStack\SITE-07\activity.db
```

A logging failure pauses scanning and blocks device actions. After restoring storage, select **Retry logging** to save the waiting messages and resume. The window stays open if messages cannot be saved during shutdown.

## Try the demonstration

The files in `FiveStack/SimulationData` contain a 120-sample scenario. At one sample per second, it repeats every two minutes.

| Sample | Event |
|---|---|
| 1–20 | All devices normal |
| 21–28 | Emergency lighting loses signal |
| 42–52 | Temperature rises above 30 °C |
| 61–63 | Lab door actuator reports a fault |
| 79–86 | Pressure drops below 95 kPa |
| 101–108 | Air quality rises above 1000 ppm |

Try unlocking the door, starting the generator or switching the lighting on. Select **Auto** on ventilation to see its speed change from 30% to 80% when air quality exceeds 1000 ppm. Use the alarm panel to acknowledge a condition, observe why Reset is blocked, then reset once every source has recovered.

## Prepare a standalone build

Publish the console before a demonstration:

```powershell
dotnet publish FiveStack.wpf -c Release -r win-x64 --self-contained -p:PublishSingleFile=true -p:IncludeNativeLibrariesForSelfExtract=true -o Release
```

Copy the complete `Release` folder to the demo laptop and run `FiveStack.wpf.exe` from that folder. Keep `SimulationData` beside the executable. This build includes the runtime for 64-bit Windows and runs without an IDE.

## Run the tests

```powershell
dotnet test FiveStack.slnx -c Release
```

The suite covers device behavior, CSV validation and replay, message delivery, command routing, ventilation modes, retained alarms and SQLite persistence/recovery. GitHub Actions builds and tests pull requests and changes pushed to `master`.

Integration tests use the short inputs in `FiveStack.Tests/Fixtures/SimulationData`; the application uses the longer demonstration files. Focused test instructions and dated results are in [docs/testing](docs/testing/). Temporary test output belongs in the ignored `TestResults` folder.

## Use the terminal checks

The terminal prototype provides quick checks of the shared backend:

```powershell
dotnet run --project FiveStack -- FiveStack.Tests/Fixtures/SimulationData
```

This command uses the short test replay. Leave off the folder argument to use the demonstration scenario. See [terminal checks](docs/testing/terminal-checks.md) for the menu and expected results.

## Find the code

| Location | Contents |
|---|---|
| `FiveStack.wpf/` | Operator console, view model, dialogs and theme |
| `FiveStack/Devices/` | Three sensors, six controllable devices and ventilation strategies |
| `FiveStack/Controllers/` | Controller interface, command routing, polling and terminal startup |
| `FiveStack/Messaging/` | Shared message records and publish/subscribe bus |
| `FiveStack/Alarms/` | Retained source alarms and acknowledgement/reset rules |
| `FiveStack/Simulation/` | CSV reader and input contracts |
| `FiveStack/Logging/` | Message snapshots, background writes and SQLite storage |
| `FiveStack.Tests/` | Automated tests and their fixtures |
| `docs/design/` | Module behavior, interfaces and dashboard screenshots |
| `docs/implementation/` | Notes for connecting and using the modules |
| `docs/testing/` | Test instructions, walkthrough draft and recorded results |

For the shared flow, start with the [controller](docs/design/scada-controller.md), [MessageBus](docs/implementation/message-bus.md), [input reader](docs/design/simulation-data-reader.md), [alarm handling](docs/implementation/alarm-system.md) and [logger](docs/implementation/data-logger.md).
