# SITE-07

SITE-07 is FiveStack's C# SCADA project for CSCN72030. It monitors a simulated research facility, bringing environmental readings, equipment controls and alarms into one application.

The system has nine devices: temperature, pressure and air-quality sensors, plus a lab door, ventilation unit, backup generator, emergency lighting, fire suppression and alarm system. Each device reads changing conditions from its own CSV file. A shared MessageBus carries readings, commands, results and alarm changes between the modules, and the DataLogger stores every message in SQLite.

The operator console is a WPF application. A terminal prototype from Sprint 1 is kept for quick checks.

![The SITE-07 operator console](docs/design/console-temperature-alarm.png)

## Running the operator console

Install the **.NET 10 SDK**, then run from the repository root:

```powershell
dotnet run --project FiveStack.wpf
```

Press **Run** to start scanning. The console then shows:

- **Annunciator lamps** for all nine devices. An alarm that has not been acknowledged flashes, an acknowledged one stays lit, an amber frame means the condition has recovered, and a hatched lamp means the device has no signal or a fault.
- **One row per device** with its health, reading, alarm limits, condition, setting and commands. A device that stops reporting keeps its last valid reading in grey with the time it was taken. A fault shows its cause; hover over it for the file and row.
- **Alarms**, with Acknowledge all and Reset. Reset works once every alarm has recovered and been acknowledged.
- **Last command** and an **event log** with every outcome, including the reason a command was rejected.

Hold stops scanning, Step scans once, and Rewind returns the data to its first sample. If SQLite logging fails, scanning and commands pause until **Retry logging** saves the waiting messages.

### The demonstration scenario

`FiveStack/SimulationData` holds a two-minute scenario that loops:

| Time | Event |
|---|---|
| 0 to 19 s | All devices normal |
| 20 to 27 s | Emergency Lighting loses signal |
| 41 to 51 s | Temperature rises above 30 °C |
| 60 to 62 s | Lab Door actuator reports a fault |
| 78 to 85 s | Pressure drops below 95 kPa |
| 100 to 107 s | Air quality rises above 1000 ppm (ventilation in Automatic switches to high speed) |

### Building a standalone copy

```powershell
dotnet publish FiveStack.wpf -c Release -r win-x64 --self-contained -p:PublishSingleFile=true -p:IncludeNativeLibrariesForSelfExtract=true -o Release
```

The `Release` folder then holds one executable and its `SimulationData` folder, and runs on 64-bit Windows 10 or 11 without installing .NET.

## Running the terminal prototype

```powershell
dotnet run --project FiveStack
```

Choose **11** to poll for ten seconds at a time; the scenario's first events start after about 20 seconds. When the alarm summary shows Active, choose **13** to see Reset blocked, **12** to acknowledge, keep polling until the condition recovers, then **13** to reset. Choose **0** to exit.

The [prototype checks](docs/testing/prototype-checks.md) use the short Sprint 1 data instead:

```powershell
dotnet run --project FiveStack -- FiveStack.Tests/Fixtures/SimulationData
```

## Running the tests

```powershell
dotnet test FiveStack.slnx --configuration Release
```

The tests cover device behavior, input validation and replay, message delivery, command routing, ventilation modes, alarm handling and SQLite logging. GitHub Actions also builds and tests pull requests and changes pushed to `master`.

## Finding your way around

| Location | What is there |
|---|---|
| `FiveStack/` | Application code, grouped into devices, messaging, simulation, alarms, logging and controllers |
| `FiveStack/SimulationData/` | The demonstration scenario, copied beside the executable when the application builds |
| `FiveStack.wpf/` | The WPF operator console |
| `FiveStack.Tests/` | Automated component and integration tests |
| `FiveStack.Tests/Fixtures/SimulationData/` | Short, predictable data the integration tests use |
| [docs/design](docs/design/) | Module designs, shared interfaces and console screenshots |
| [docs/implementation](docs/implementation/) | Notes on using and connecting the implemented modules |
| [docs/testing](docs/testing/) | Test instructions, reports and saved results |
| `.github/workflows/` | Build and test workflow |

For the shared parts of the application, start with the [controller notes](docs/design/scada-controller.md), [MessageBus usage](docs/implementation/message-bus.md), [simulation reader](docs/design/simulation-data-reader.md), [alarm implementation](docs/implementation/alarm-system.md) and [DataLogger](docs/implementation/data-logger.md).
