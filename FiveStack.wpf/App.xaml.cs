
using System;
using System.IO;
using System.Windows;
using FiveStack.Controllers;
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

        protected override void OnStartup(StartupEventArgs e)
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
                    });


                var window = new MainWindow(_controller, _simulation);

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

                Shutdown();
            }
        }

        protected override void OnExit(ExitEventArgs e)
        {
            _controller?.Dispose();
            _labDoor?.Dispose();
            _simulation?.Dispose();

            base.OnExit(e);
        }
    }
}
