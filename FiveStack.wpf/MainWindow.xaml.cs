
using System;
using System.Threading;
using System.Threading.Tasks;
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
        private readonly SemaphoreSlim _readerGate = new(1, 1);

        private bool _closing;
        private int _operationsInProgress;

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

        private async Task PollAsync()
        {
            if (_closing)
                return;

            // Skip an overlapping timer tick rather than queueing
            // multiple readings.
            if (!await _readerGate.WaitAsync(0))
                return;

            Interlocked.Increment(ref _operationsInProgress);

            try
            {
                if (!_closing)
                    await Task.Run(() => _viewModel.Refresh());
            }
            finally
            {
                _readerGate.Release();
                Interlocked.Decrement(ref _operationsInProgress);
            }
        }

        private async Task ResetAsync()
        {
            if (_closing)
                return;

            await _readerGate.WaitAsync();
            Interlocked.Increment(ref _operationsInProgress);

            try
            {
                if (!_closing)
                    await Task.Run(() => _simulation.Reset());
            }
            finally
            {
                _readerGate.Release();
                Interlocked.Decrement(ref _operationsInProgress);
            }
        }

        private async void SimulationTimer_Tick(
            object? sender, EventArgs e)
        {
            await PollAsync();
        }

        private async void StartSimulation_Click(
            object sender, RoutedEventArgs e)
        {
            if (_simulationTimer.IsEnabled || _closing)
                return;

            _simulationTimer.Start();
            _viewModel.SimulationStatus = "Simulation running";

            await PollAsync();
        }

        private void StopSimulation_Click(
            object sender, RoutedEventArgs e)
        {
            _simulationTimer.Stop();
            _viewModel.SimulationStatus = "Simulation stopped";
        }

        private async void StepSimulation_Click(
            object sender, RoutedEventArgs e)
        {
            _simulationTimer.Stop();
            _viewModel.SimulationStatus = "Stepping simulation";

            await PollAsync();

            if (!_closing)
                _viewModel.SimulationStatus = "Simulation paused";
        }

        private async void ResetSimulation_Click(
            object sender, RoutedEventArgs e)
        {
            _simulationTimer.Stop();
            _viewModel.SimulationStatus = "Resetting simulation";

            await ResetAsync();

            if (!_closing)
                _viewModel.SimulationStatus = "Simulation reset";
        }

        private async void Refresh_Click(
            object sender, RoutedEventArgs e)
        {
            await PollAsync();
        }

        private void LockDoor_Click(
            object sender, RoutedEventArgs e)
        {
            _viewModel.SendDoorCommand("Lock");
        }

        private void UnlockDoor_Click(
            object sender, RoutedEventArgs e)
        {
            _viewModel.SendDoorCommand("Unlock");
        }

        private async void MainWindow_Closed(
            object? sender, EventArgs e)
        {
            _closing = true;
            _simulationTimer.Stop();
            _simulationTimer.Tick -= SimulationTimer_Tick;

            await _readerGate.WaitAsync();

            try
            {
                _viewModel.Dispose();
            }
            finally
            {
                _readerGate.Release();
            }
        }
    }
}
