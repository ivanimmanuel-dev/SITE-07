# SITE-07

<p align="center">
  <img src="FiveStack.wpf/Assets/logo.png" alt="SITE-07" width="128" />
</p>

<p align="center">
  <strong>Monitor. Contain. Control.</strong>
</p>

Keep the facility in view. SITE-07 brings environmental readings, equipment controls and alarms into one operator console, so you can see what needs attention and respond from the same screen.

![SITE-07 operator console](docs/design/console-temperature-alarm.png)

### The facility at a glance

Watch temperature, pressure and air quality alongside the systems that support the facility. Each of the nine devices shows its reading, availability and condition, with alarm limits beside the value.

If a device loses signal, its last valid reading stays visible with the time it was taken. A fault identifies the affected device and its cause.

### Control the equipment

Lock the lab door, adjust ventilation, start the generator or switch emergency lighting on. The selected setting stays visible, and each action returns feedback showing whether it was accepted or why it was rejected.

Ventilation can follow air quality in **Auto** or use a speed you choose in **Manual**. Fire suppression must be armed before activation, with a separate confirmation before the command is sent.

### Follow an alarm through to reset

Flashing lamps draw attention to active reading alarms that have not been acknowledged. The alarm panel keeps each source visible as its condition changes.

**Acknowledge all** records that you have seen the alarms. Once their conditions have recovered, every alarm is acknowledged and all devices are Online with valid readings, **Reset** clears the retained records. If reset is blocked, the console explains why.

### Keep a record of what happened

Readings, commands, results and alarm changes are saved in SQLite. The event log shows recent activity while you work.

If storage fails, the console holds scanning and keeps unsaved messages queued. Restore storage and select **Retry logging** to save them and continue. Closing waits for those messages to be saved.

## Try SITE-07

Press **Run** to begin scanning. Use **Hold** to pause on a condition or **Step** to advance one sample at a time.

The included two-minute scenario starts with normal conditions, then introduces a lost signal, rising temperature, an actuator fault, a pressure drop and an air-quality alarm. Try a device control, acknowledge an alarm and follow its recovery. Select **Auto** on ventilation to see it respond to changing air quality.

**Rewind** returns the inputs to their first sample while keeping equipment settings and retained alarms. Restart the application to restore the initial settings.

## Run locally

Use Windows and the **.NET 10 SDK**. From the repository root:

```powershell
dotnet build FiveStack.slnx -c Release
dotnet run --project FiveStack.wpf -c Release --no-build
```

The database is created automatically at `%LOCALAPPDATA%\FiveStack\SITE-07\activity.db`.

## Build a standalone copy

```powershell
dotnet publish FiveStack.wpf -c Release -r win-x64 --self-contained -p:PublishSingleFile=true -p:IncludeNativeLibrariesForSelfExtract=true -o Release
```

Copy the complete `Release` folder to a 64-bit Windows laptop and open `FiveStack.wpf.exe`. Keep `SimulationData` beside it. This build includes the runtime and runs without an IDE.

## Technology

Built with C#, .NET 10 and WPF. A shared publish/subscribe MessageBus connects the SCADA modules, ventilation uses separate Manual and Automatic strategies, and Microsoft.Data.Sqlite provides persistent message storage.

Devices read looped CSV inputs from `FiveStack/SimulationData` for repeatable facility scenarios. Automated integration tests use separate short fixtures in `FiveStack.Tests/Fixtures/SimulationData`.

## Tests

```powershell
dotnet test FiveStack.slnx -c Release
```

Tests cover the devices, input validation, message delivery, command routing, ventilation modes, retained alarms and SQLite recovery.

GitHub Actions builds and tests pull requests and updates to `master`.

The terminal prototype is available for backend checks:

```powershell
dotnet run --project FiveStack -- FiveStack.Tests/Fixtures/SimulationData
```

See [terminal checks](docs/testing/terminal-checks.md) for its menu and expected results.

## Repository layout

The operator console is in `FiveStack.wpf`, the SCADA modules are in `FiveStack`, and automated tests are in `FiveStack.Tests`.

See the [module guides](docs/design/) for interfaces and behavior, and [test records](docs/testing/) for verification.

## Contributors

SITE-07 was developed by [Ivan Immanuel Shaji](https://github.com/ivanimmanuel-dev), [Navkirat Kaur](https://github.com/Navkiratkaur19), [Leslie Dountio Lontsi](https://github.com/SashaLontsi), [Roy Anadebe](https://github.com/roy4506), and [Mauricio Ardon Hernandez](https://github.com/Mardonhdz).
