
using System;
using System.Collections.ObjectModel;
using System.ComponentModel;
using System.Linq;
using System.Runtime.CompilerServices;
using System.Windows;
using FiveStack.Controllers;
using FiveStack.Messaging;

namespace FiveStack.wpf;

public sealed class DeviceDisplay : INotifyPropertyChanged
{
    private string _reading = "Unavailable";
    private string _status = "Unknown";
    private string _alarm = "Unknown";
    private string _controlState = "";

    public string DeviceId { get; }

    public string Reading
    {
        get => _reading;
        set
        {
            _reading = value;
            OnPropertyChanged();
        }
    }

    public string Status
    {
        get => _status;
        set
        {
            _status = value;
            OnPropertyChanged();
        }
    }

    public string Alarm
    {
        get => _alarm;
        set
        {
            _alarm = value;
            OnPropertyChanged();
        }
    }

    public string ControlState
    {
        get => _controlState;
        set
        {
            _controlState = value;
            OnPropertyChanged();
        }
    }

    public DeviceDisplay(string deviceId)
    {
        DeviceId = deviceId;
    }

    public event PropertyChangedEventHandler? PropertyChanged;

    private void OnPropertyChanged(
        [CallerMemberName] string? name = null)
    {
        PropertyChanged?.Invoke(
            this,
            new PropertyChangedEventArgs(name));
    }
}

public sealed class MainDashboardViewModel :
    INotifyPropertyChanged, IDisposable
{
    private readonly SCADAController _controller;
    private readonly System.Windows.Threading.Dispatcher _dispatcher;

    private bool _disposed;
    private string _feedback = "Ready";
    private string _simulationStatus = "Simulation stopped";

    public ObservableCollection<DeviceDisplay> Devices { get; } = new();

    public string Feedback
    {
        get => _feedback;
        private set
        {
            _feedback = value;
            OnPropertyChanged();
        }
    }

    public string SimulationStatus
    {
        get => _simulationStatus;
        set
        {
            _simulationStatus = value;
            OnPropertyChanged();
        }
    }

    public MainDashboardViewModel(SCADAController controller)
    {
        _controller = controller
            ?? throw new ArgumentNullException(nameof(controller));

        _dispatcher = Application.Current?.Dispatcher
            ?? System.Windows.Threading.Dispatcher.CurrentDispatcher;

        _controller.TelemetryReceived += OnTelemetry;
        _controller.CommandCompleted += OnCommandCompleted;
    }

    private void OnTelemetry(TelemetryRecord telemetry)
    {
        if (_disposed)
            return;

        _dispatcher.BeginInvoke(() =>
        {
            if (_disposed)
                return;

            var device = Devices.FirstOrDefault(
                d => d.DeviceId == telemetry.DeviceId);

            if (device == null)
            {
                device = new DeviceDisplay(
                    telemetry.DeviceId ?? "Unknown");

                Devices.Add(device);
            }

            device.Status =
                telemetry.OperatingStatus.ToString();

            device.Alarm =
                telemetry.LocalAlarmState.ToString();

            device.ControlState =
                telemetry.ControlState;

            device.Reading =
                telemetry.OperatingStatus == OperatingStatus.Online
                && telemetry.Value.HasValue
                && double.IsFinite(telemetry.Value.Value)
                    ? $"{telemetry.Value.Value:0.##} {telemetry.Unit}"
                    : "Unavailable";
        });
    }

    private void OnCommandCompleted(CommandResult result)
    {
        if (_disposed)
            return;

        _dispatcher.BeginInvoke(() =>
        {
            if (_disposed)
                return;

            Feedback = result.Accepted
                ? $"{result.DeviceId}: {result.Action} accepted. State: {result.ControlState}"
                : $"{result.DeviceId}: {result.Action} rejected. {result.Reason}";
        });
    }

    public void SendDoorCommand(string action)
    {
        if (_disposed)
            throw new ObjectDisposedException(
                nameof(MainDashboardViewModel));

        try
        {
            _controller.SendCommand("LabDoor", action);
        }
        catch (Exception ex)
        {
            Feedback = $"Command error: {ex.Message}";
        }
    }

    public void Refresh()
    {
        if (_disposed)
            throw new ObjectDisposedException(
                nameof(MainDashboardViewModel));

        try
        {
            _controller.PollOnce();
        }
        catch (Exception ex)
        {
            Feedback = $"Polling error: {ex.Message}";
        }
    }

    public event PropertyChangedEventHandler? PropertyChanged;

    private void OnPropertyChanged(
        [CallerMemberName] string? name = null)
    {
        PropertyChanged?.Invoke(
            this,
            new PropertyChangedEventArgs(name));
    }

    public void Dispose()
    {
        if (_disposed)
            return;

        _disposed = true;

        _controller.TelemetryReceived -= OnTelemetry;
        _controller.CommandCompleted -= OnCommandCompleted;
    }
}
