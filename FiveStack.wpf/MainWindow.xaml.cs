
using System;
using System.ComponentModel;
using System.Threading;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Threading;
using FiveStack.Controllers;
using FiveStack.Logging;
using FiveStack.Simulation;

namespace FiveStack.wpf
{
    public partial class MainWindow : Window
    {
        private readonly MainDashboardViewModel _viewModel;
        private readonly SimulationDataReader _simulation;
        private readonly DispatcherTimer _simulationTimer;
        private readonly SemaphoreSlim _readerGate = new(1, 1);

        private readonly DataLogger? _logger;
        private bool _closing;
        private bool _readyToClose;

        public MainWindow(
            SCADAController controller,
            SimulationDataReader simulation,
            DataLogger? logger = null)
        {
            InitializeComponent();

            _simulation = simulation;
            _logger = logger;
            if (_logger != null)
            {
                _logger.StatusChanged += OnLoggingStatus;
                OnLoggingStatus(_logger.Status);
            }
            _viewModel = new MainDashboardViewModel(controller);
            DataContext = _viewModel;

            _simulationTimer = new DispatcherTimer
            {
                Interval = TimeSpan.FromSeconds(1)
            };

            _simulationTimer.Tick += SimulationTimer_Tick;
            Closing += MainWindow_Closing;
        }

        private void OnLoggingStatus(LoggingStatus status)
        {
            Dispatcher.BeginInvoke(() =>
            {
                LoggingStatusText.Text = status.Error != null
                    ? $"Logging paused — {status.Error} | Unsaved messages: {status.PendingCount}"
                    : $"SQLite logging — {(status.Ready ? "Ready" : "Saving")} | Unsaved messages: {status.PendingCount}";
            });
        }

        private async void RetryLogging_Click(object sender, RoutedEventArgs e)
        {
            if (_logger != null && !_closing)
                await _logger.RetryAsync();
        }

        private async Task PollAsync()
        {
            if (_closing)
                return;

            // Skip an overlapping timer tick rather than queueing
            // multiple readings.
            if (!await _readerGate.WaitAsync(0))
                return;

            try
            {
                if (!_closing)
                    await Task.Run(() => _viewModel.Refresh());
            }
            finally
            {
                _readerGate.Release();
            }
        }

        private async Task ResetAsync()
        {
            if (_closing)
                return;

            await _readerGate.WaitAsync();

            try
            {
                if (!_closing)
                    await Task.Run(() => _simulation.Reset());
            }
            finally
            {
                _readerGate.Release();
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

        private async void MainWindow_Closing(object? sender, CancelEventArgs e)
        {
            if (_readyToClose)
                return;

            e.Cancel = true;
            if (_closing)
                return;

            _closing = true;
            IsEnabled = false;
            _simulationTimer.Stop();

            // Let the first Closing event return before asking WPF to close again.
            await Dispatcher.Yield(DispatcherPriority.Background);
            await _readerGate.WaitAsync();

            try
            {
                if (_logger != null)
                {
                    if (!await _logger.TryCloseAsync())
                    {
                        _closing = false;
                        IsEnabled = true;
                        MessageBox.Show(this, "Messages are still unsaved. Restore storage and select Retry logging before closing.",
                            "Unsaved messages", MessageBoxButton.OK, MessageBoxImage.Warning);
                        return;
                    }
                    await _logger.DisposeAsync();
                    _logger.StatusChanged -= OnLoggingStatus;
                }
                _simulationTimer.Tick -= SimulationTimer_Tick;
                _viewModel.Dispose();
                _readyToClose = true;
            }
            finally
            {
                _readerGate.Release();
            }

            Close();
        }
    }
}
