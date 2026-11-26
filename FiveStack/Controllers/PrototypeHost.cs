using FiveStack.Alarms;
using FiveStack.Logging;
using FiveStack.Devices;
using FiveStack.Messaging;
using FiveStack.Simulation;

namespace FiveStack.Controllers;

// Composes the terminal and integration-test backend with one bus and all nine devices.
// Disposal releases subscriptions and input files before closing the bus.
public sealed class PrototypeHost : IDisposable
{
    private readonly MessageBus _bus = new();
    private readonly SimulationDataReader _input;
    private readonly IMonitoredDevice[] _devices;

    public PrototypeHost(string? simulationDataDirectory = null, bool enableLogging = false, string? databasePath = null)
    {
        _input = new SimulationDataReader(simulationDataDirectory);
        if (enableLogging)
        {
            Logger = new DataLogger(_bus, new SqliteMessageStore(databasePath));
            Logger.FlushAsync().GetAwaiter().GetResult();
        }
        AlarmManager = new AlarmManager(_bus);

        // AirQualitySensor comes before VentilationUnit so Automatic mode sees each new
        // reading in the same cycle. AlarmSystem runs last to report the resulting summary.
        _devices =
        [
            new TemperatureSensor(_input, _bus),
            new PressureSensor(_input, _bus),
            new AirQualitySensor(_input, _bus),
            new LabDoor(_input, _bus),
            new VentilationUnit(_input, _bus),
            new BackupGenerator(_input, _bus),
            new EmergencyLighting(_input, _bus),
            new FireSuppression(_input, _bus),
            new AlarmSystem(_input, _bus, AlarmManager)
        ];

        Controller = new SCADAController(_bus, _devices, Logger);
    }

    public DataLogger? Logger { get; }

    public SCADAController Controller { get; }

    public AlarmManager AlarmManager { get; }

    public IReadOnlyList<IMonitoredDevice> Devices => _devices;

    public void Dispose()
    {
        if (Logger != null)
            Logger.DisposeAsync().AsTask().GetAwaiter().GetResult();
        Controller.Dispose();
        for (int i = _devices.Length - 1; i >= 0; i--)
        {
            (_devices[i] as IDisposable)?.Dispose();
        }
        AlarmManager.Dispose();
        _input.Dispose();
        _bus.Dispose();
    }
}
