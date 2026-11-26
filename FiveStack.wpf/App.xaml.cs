
using System;
using System.IO;
using System.Windows;
using FiveStack.Alarms;
using FiveStack.Controllers;
using FiveStack.Logging;
using FiveStack.Devices;
using FiveStack.Messaging;
using FiveStack.Simulation;

namespace FiveStack.wpf
{
    public partial class App : Application
    {
        private SimulationDataReader? _simulation;
        private IMonitoredDevice[] _devices = [];
        private AlarmManager? _alarms;
        private SCADAController? _controller;
        private MessageBus? _bus;
        private DataLogger? _logger;

        protected override async void OnStartup(StartupEventArgs e)
        {
            base.OnStartup(e);

            try
            {
                // SimulationData holds a two-minute looping scenario: lost signal, a temperature
                // excursion, an actuator fault, a pressure dip and an air-quality spike.
                string simulationDirectory = Path.Combine(
                    AppContext.BaseDirectory,
                    "SimulationData");

                _simulation = new SimulationDataReader(
                    simulationDirectory);

                var bus = new MessageBus();
                _bus = bus;

                // DataLogger subscribes before any device publishes (REQ-FUN-019).
                _logger = new DataLogger(bus, new SqliteMessageStore());
                await _logger.FlushAsync();

                _alarms = new AlarmManager(bus);

                // Same order as PrototypeHost: AirQualitySensor before VentilationUnit so
                // Automatic mode sees each new reading in the same cycle; AlarmSystem last.
                _devices =
                [
                    new TemperatureSensor(_simulation, bus),
                    new PressureSensor(_simulation, bus),
                    new AirQualitySensor(_simulation, bus),
                    new LabDoor(_simulation, bus),
                    new VentilationUnit(_simulation, bus),
                    new BackupGenerator(_simulation, bus),
                    new EmergencyLighting(_simulation, bus),
                    new FireSuppression(_simulation, bus),
                    new AlarmSystem(_simulation, bus, _alarms)
                ];

                _controller = new SCADAController(bus, _devices, _logger);

                var window = new MainWindow(_controller, _simulation, _alarms, _logger);

                MainWindow = window;
                window.Show();
            }
            catch (Exception ex)
            {
                MessageBox.Show(
                    ex.ToString(),
                    "FiveStack Startup Error",
                    MessageBoxButton.OK,
                    MessageBoxImage.Error);

                if (_logger != null)
                    await _logger.DisposeAsync();
                Shutdown();
            }
        }

        protected override void OnExit(ExitEventArgs e)
        {
            _controller?.Dispose();
            for (int i = _devices.Length - 1; i >= 0; i--)
                (_devices[i] as IDisposable)?.Dispose();
            _alarms?.Dispose();
            _simulation?.Dispose();
            _bus?.Dispose();

            base.OnExit(e);
        }
    }
}
