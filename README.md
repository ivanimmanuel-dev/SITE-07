# SITE-07

FiveStack's research-facility SCADA project for CSCN72030.

The current terminal prototype monitors nine simulated devices and supports six controllable devices through one shared MessageBus. It includes independent CSV replay, manual/automatic ventilation and retained alarms. The WPF HMI and SQLite logging are the next integration work.

## Build, run and test

Install the .NET 10 SDK. From the repository root:

```powershell
dotnet build FiveStack.slnx --configuration Release
dotnet run --project FiveStack
dotnet test FiveStack.slnx --configuration Release
```

Choose **1** to read all devices once or **11** for ten automatic polling cycles. Readings must arrive before commands are accepted. Options **12**, **13** and **14** acknowledge, reset and list retained alarms. See [prototype checks](docs/testing/Prototype-Checks.md) for the full menu and alarm walkthrough.

## Repository layout

| Folder | Contents |
|---|---|
| `FiveStack/` | Application code |
| `FiveStack.Tests/` | Automated component and integration tests |
| `FiveStack/SimulationData/` | Nine CSV files copied beside the executable during build |
| `docs/design/` | Class designs, shared contracts and planned lifecycle |
| `docs/implementation/` | Module behavior and usage notes |
| `docs/testing/` | Manual checks, test reports and saved test evidence |
| `.github/workflows/` | Build and test workflow |

## Documentation

- [Controller, generator and lighting](docs/design/Controller-Design.md)
- [MessageBus design](docs/design/MessageBus-Design.md) and [usage](docs/implementation/MessageBus-Usage.md)
- [Simulation input](docs/design/SimulationDataReader-Design.md)
- [AlarmManager design](docs/design/AlarmManager-Design.md) and [alarm implementation](docs/implementation/AlarmSystem-Implementation.md)
- [DataLogger design](docs/design/DataLogger-Design.md)
- [Prototype and test instructions](docs/testing/Prototype-Checks.md)

Device logic is separate from the HMI. Commands and updates use the shared message types; simulated condition values do not overwrite operator settings. Production code and automated tests are C#. The planned common graphical HMI uses WPF on Windows.

GitHub Actions builds and tests pull requests and pushes to `master`. Work is reviewed through pull requests before merging.
