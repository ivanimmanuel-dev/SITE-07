
using System;
using System.Windows;
using System.Windows.Threading;
using FiveStack.Controllers;
using FiveStack.Simulation;

namespace FiveStack.wpf
{
    public partial class MainWindow : Window
    {
        private readonly MainDashboardViewModel _viewModel;
        private readonly SimulationDataReader _simulation;
        private readonly DispatcherTimer _simulationTimer;

        public MainWindow(
            SCADAController controller,
            SimulationDataReader simulation)
        {
            InitializeComponent();

            _simulation = simulation;

            _viewModel = new MainDashboardViewModel(controller);
            DataContext = _viewModel;

            _simulationTimer = new DispatcherTimer
            {
                Interval = TimeSpan.FromSeconds(1)
            };

            _simulationTimer.Tick += SimulationTimer_Tick;

            Closed += MainWindow_Closed;
        }

        // Automatically advances CSV readings every second.
        private void SimulationTimer_Tick(
            object? sender,
            EventArgs e)
        {
            _viewModel.Refresh();
        }

        // Starts automatic simulation.
        private void StartSimulation_Click(
            object sender,
            RoutedEventArgs e)
        {
            if (_simulationTimer.IsEnabled)
                return;

            _simulationTimer.Start();

            _viewModel.SimulationStatus = "Simulation running";

            _viewModel.Refresh();
        }

        // Stops automatic simulation.
        private void StopSimulation_Click(
            object sender,
            RoutedEventArgs e)
        {
            _simulationTimer.Stop();

            _viewModel.SimulationStatus = "Simulation stopped";
        }

        // Advances one reading from the CSV.
        private void StepSimulation_Click(
            object sender,
            RoutedEventArgs e)
        {
            _simulationTimer.Stop();

            _viewModel.SimulationStatus =
                "Simulation paused - stepped once";

            _viewModel.Refresh();
        }

        // Resets CSV playback to the beginning.
        private void ResetSimulation_Click(
            object sender,
            RoutedEventArgs e)
        {
            _simulationTimer.Stop();

            _simulation.Reset();

            _viewModel.SimulationStatus = "Simulation reset";
        }

        // Manually refreshes device readings.
        private void Refresh_Click(
            object sender,
            RoutedEventArgs e)
        {
            _viewModel.Refresh();
        }

        // Sends a lock command to LabDoor.
        private void LockDoor_Click(
            object sender,
            RoutedEventArgs e)
        {
            _viewModel.SendDoorCommand("Lock");
        }

        // Sends an unlock command to LabDoor.
        private void UnlockDoor_Click(
            object sender,
            RoutedEventArgs e)
        {
            _viewModel.SendDoorCommand("Unlock");
        }

        // Cleans up when the HMI closes.
        private void MainWindow_Closed(
            object? sender,
            EventArgs e)
        {
            _simulationTimer.Stop();
            _simulationTimer.Tick -= SimulationTimer_Tick;

            _viewModel.Dispose();
        }
    }
}
