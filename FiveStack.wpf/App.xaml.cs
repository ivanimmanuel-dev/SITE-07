
using System;
using System.IO;
using System.Windows;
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
        private LabDoor? _labDoor;
        private SCADAController? _controller;
        private MessageBus? _bus;
        private DataLogger? _logger;

        protected override async void OnStartup(StartupEventArgs e)
        {
            base.OnStartup(e);

            try
            {
                string simulationDirectory = Path.Combine(
                    AppContext.BaseDirectory,
                    "SimulationData");

                _simulation = new SimulationDataReader(
                    simulationDirectory);

                var bus = new MessageBus();
                _bus = bus;
                _logger = new DataLogger(bus, new SqliteMessageStore());
                await _logger.FlushAsync();


                _labDoor = new LabDoor(_simulation, bus);

                var temperatureSensor = new TemperatureSensor(
                    _simulation,
                    bus);

                _controller = new SCADAController(
                    bus,
                    new IMonitoredDevice[]
                    {
                         _labDoor,
                       temperatureSensor
                    }, _logger);


                var window = new MainWindow(_controller, _simulation, _logger);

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
            _labDoor?.Dispose();
            _simulation?.Dispose();
            _bus?.Dispose();

            base.OnExit(e);
        }
    }
}
