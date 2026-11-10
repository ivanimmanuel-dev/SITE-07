# SITE-07

SITE-07 is FiveStack's C# SCADA project for CSCN72030. It monitors a simulated research facility, bringing environmental readings, equipment controls and alarms into one application.

The system has nine devices: temperature, pressure and air-quality sensors, plus a lab door, ventilation unit, backup generator, emergency lighting, fire suppression and alarm system. Each device reads changing conditions from its own CSV file. A shared MessageBus carries readings, commands, results and alarm changes between the modules.

The connected prototype currently runs in a terminal. The WPF dashboard will provide the graphical HMI, and SQLite logging is planned for Sprint 2.

## Running the prototype

Install the **.NET 10 SDK**, then run these commands from the repository root:

```powershell
dotnet build FiveStack.slnx --configuration Release
dotnet run --project FiveStack
```

Start with **1** to load one set of readings, or **11** to poll automatically for ten cycles. Once a device has reported a valid reading, you can try its controls from the menu.

For the alarm flow, enter **1, 1, 12, 13, 1, 13** in order. This raises alarms, acknowledges them, shows why Reset is blocked while a condition is active, then clears and resets them. Choose **0** to exit.

The [prototype checks](docs/testing/prototype-checks.md) explain the full menu and expected results.

## Running the tests

```powershell
dotnet test FiveStack.slnx --configuration Release
```

The tests cover device behavior, input validation and replay, message delivery, command routing, ventilation modes and alarm handling. GitHub Actions also builds and tests pull requests and changes pushed to `master`.

## Finding your way around

| Location | What is there |
|---|---|
| `FiveStack/` | Application code, grouped into devices, messaging, simulation, alarms and controllers |
| `FiveStack.Tests/` | Automated component and integration tests |
| `FiveStack/SimulationData/` | CSV inputs, copied beside the executable when the application builds |
| [docs/design](docs/design/) | Module designs and shared interfaces |
| [docs/implementation](docs/implementation/) | Notes on using and connecting the implemented modules |
| [docs/testing](docs/testing/) | Test instructions, reports and saved results |
| `.github/workflows/` | Build and test workflow |

For the shared parts of the application, start with the [controller notes](docs/design/scada-controller.md), [MessageBus usage](docs/implementation/message-bus.md), [simulation reader](docs/design/simulation-data-reader.md) and [alarm implementation](docs/implementation/alarm-system.md). The [DataLogger design](docs/design/data-logger.md) describes the planned SQLite storage and recovery behavior.
