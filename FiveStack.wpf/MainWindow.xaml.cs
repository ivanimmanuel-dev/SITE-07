using System;
using System.Collections.Specialized;
using System.ComponentModel;
using System.Windows.Controls;
using System.Threading;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Threading;
using FiveStack.Alarms;
using FiveStack.Controllers;
using FiveStack.Logging;
using FiveStack.Simulation;

namespace FiveStack.wpf
{
    public partial class MainWindow : Window
    {
        // The screen is laid out for this client size and scaled uniformly to fit the window.
        private const double DesignWidth = 1264;
        private const double DesignHeight = 681;
        private const double MaxScale = 1.6;
        private const double EventLine = 22;

        private readonly MainDashboardViewModel _viewModel;
        private readonly SimulationDataReader _simulation;
        private readonly DispatcherTimer _scanTimer;
        private readonly DispatcherTimer _clockTimer;
        private readonly SemaphoreSlim _readerGate = new(1, 1);
        private readonly DataLogger? _logger;

        private bool _closing;
        private bool _readyToClose;
        private bool _loggingFailed;
        private bool _resumeAfterLogging;
        private bool _retrying;

        // The event log keeps the newest entry in view unless the operator has scrolled down to read history.
        private ScrollViewer? _eventScroll;
        private bool _followLog = true;

        public MainWindow(
            IController controller,
            SimulationDataReader simulation,
            IAlarmActions alarms,
            DataLogger? logger = null)
        {
            InitializeComponent();
            Theme.WindowFrame.FitToWorkArea(this, preferredWidth: 1440, preferredHeight: 860);
            SourceInitialized += (_, _) => Theme.WindowFrame.ApplyDarkTitleBar(this);

            _simulation = simulation;
            _logger = logger;

            _viewModel = new MainDashboardViewModel(controller, alarms)
            {
                ConfirmActivation = device => DialogWindow.ConfirmActivation(this, device)
            };
            DataContext = _viewModel;

            _scanTimer = new DispatcherTimer { Interval = TimeSpan.FromSeconds(1) };
            _scanTimer.Tick += ScanTimer_Tick;

            _clockTimer = new DispatcherTimer { Interval = TimeSpan.FromMilliseconds(250) };
            _clockTimer.Tick += (_, _) => UpdateClock();
            UpdateClock();
            _clockTimer.Start();

            if (_logger != null)
            {
                _logger.StatusChanged += OnLoggingStatus;
                OnLoggingStatus(_logger.Status);
            }

            Viewport.SizeChanged += (_, _) => Rescale();

            // Show whole event lines only, so the log never ends on half an entry.
            EventHost.SizeChanged += (_, e) =>
                EventList.MaxHeight = Math.Max(EventLine, Math.Floor(e.NewSize.Height / EventLine) * EventLine);
            Loaded += (_, _) =>
            {
                RunButton.Focus();
                EventList.ApplyTemplate();
                _eventScroll = EventList.Template.FindName("EventScroll", EventList) as ScrollViewer;
                if (_eventScroll != null)
                    _eventScroll.ScrollChanged += EventScroll_ScrollChanged;
            };
            _viewModel.Events.CollectionChanged += Events_CollectionChanged;
            Closing += MainWindow_Closing;
        }

        private void Rescale()
        {
            double scale = Math.Min(Viewport.ActualWidth / DesignWidth, Viewport.ActualHeight / DesignHeight);
            scale = Math.Clamp(scale, 1.0, MaxScale);
            ScreenScale.ScaleX = scale;
            ScreenScale.ScaleY = scale;
        }

        // Only the operator's own scrolling changes whether the log follows new entries.
        private void EventScroll_ScrollChanged(object sender, ScrollChangedEventArgs e)
        {
            if (_eventScroll != null && e.ExtentHeightChange == 0)
                _followLog = _eventScroll.VerticalOffset < 0.5;
        }

        private void Events_CollectionChanged(object? sender, NotifyCollectionChangedEventArgs e)
        {
            if (_eventScroll is null || e.Action != NotifyCollectionChangedAction.Add || e.NewItems is null)
                return;

            if (_followLog)
                _eventScroll.ScrollToTop();
            else
                // Reading history: keep the same entries in view while new ones arrive above.
                _eventScroll.ScrollToVerticalOffset(_eventScroll.VerticalOffset + e.NewItems.Count);
        }

        private void UpdateClock() => SiteClock.Text = DateTime.Now.ToString("HH:mm:ss");

        // ---------------- Logging (REQ-FUN-021) ----------------

        private void OnLoggingStatus(LoggingStatus status)
        {
            Dispatcher.BeginInvoke(() =>
            {
                if (_closing)
                    return;

                bool failed = status.Error is not null;

                if (failed && !_loggingFailed)
                {
                    // Stop scanning instead of letting every scan fail quietly.
                    _loggingFailed = true;
                    _resumeAfterLogging = _scanTimer.IsEnabled;
                    _scanTimer.Stop();
                    _viewModel.LoggingFailed();
                }
                else if (!failed && _loggingFailed && status.Ready)
                {
                    _loggingFailed = false;
                    _viewModel.LoggingRecovered(_resumeAfterLogging);
                    if (_resumeAfterLogging)
                        _scanTimer.Start();
                }

                _viewModel.ShowLogging(status, _retrying);
            });
        }

        private async void RetryLogging_Click(object sender, RoutedEventArgs e)
        {
            if (_logger is null || _closing || _retrying)
                return;

            _retrying = true;
            _viewModel.ShowLogging(_logger.Status, retrying: true);
            try
            {
                await _logger.RetryAsync();
            }
            finally
            {
                _retrying = false;
                OnLoggingStatus(_logger.Status);
            }
        }

        // ---------------- Scanning ----------------

        private async Task ScanAsync()
        {
            if (_closing || _loggingFailed)
                return;

            // Skip an overlapping tick rather than queueing scans.
            if (!await _readerGate.WaitAsync(0))
                return;

            try
            {
                if (!_closing && await Task.Run(_viewModel.Refresh))
                    _viewModel.ScanCompleted();
            }
            finally
            {
                _readerGate.Release();
            }
        }

        private async void ScanTimer_Tick(object? sender, EventArgs e) => await ScanAsync();

        private async void Run_Click(object sender, RoutedEventArgs e)
        {
            if (_scanTimer.IsEnabled || _closing || _loggingFailed)
                return;

            _scanTimer.Start();
            _viewModel.StartScanning();
            await ScanAsync();
        }

        private void Hold_Click(object sender, RoutedEventArgs e)
        {
            _scanTimer.Stop();
            _viewModel.HoldScanning(log: true);
        }

        private async void Step_Click(object sender, RoutedEventArgs e)
        {
            if (_loggingFailed)
                return;

            _scanTimer.Stop();
            _viewModel.HoldScanning(log: false);
            await ScanAsync();
        }

        private async void Rewind_Click(object sender, RoutedEventArgs e)
        {
            if (_closing || _loggingFailed)
                return;

            _scanTimer.Stop();
            _viewModel.HoldScanning(log: false);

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

            if (!_closing)
                _viewModel.Rewound();
        }

        // ---------------- Closing ----------------

        private async void MainWindow_Closing(object? sender, CancelEventArgs e)
        {
            if (_readyToClose)
                return;

            e.Cancel = true;
            if (_closing)
                return;

            _closing = true;
            IsEnabled = false;
            bool wasScanning = _scanTimer.IsEnabled;
            _scanTimer.Stop();
            _clockTimer.Stop();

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
                        _clockTimer.Start();
                        if (wasScanning && !_loggingFailed)
                            _scanTimer.Start();
                        // Status callbacks received during closing were skipped. Restore recovery controls.
                        OnLoggingStatus(_logger.Status);
                        DialogWindow.UnsavedMessages(this, _logger.PendingCount);
                        return;
                    }
                    await _logger.DisposeAsync();
                    _logger.StatusChanged -= OnLoggingStatus;
                }
                _scanTimer.Tick -= ScanTimer_Tick;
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
