using FiveStack.Devices;
using FiveStack.Messaging;
using FiveStack.Logging;

namespace FiveStack.Controllers;

public sealed class SCADAController : IController, IDisposable
{
    private readonly IMessageBus _bus;
    private readonly ILoggingGuard? _logging;
    private readonly Dictionary<string, IMonitoredDevice> _devices;
    private readonly IDisposable _telemetrySubscription;
    private readonly IDisposable _resultSubscription;
    private readonly object _lock = new();

    private readonly Dictionary<string, TelemetryRecord> _latestTelemetry = new();
    private readonly Dictionary<string, long> _updateSequences = new();
    private bool _disposed;

    // These callbacks run on the publishing thread.
    // A WPF subscriber must dispatch updates to its UI thread.
    public event Action<TelemetryRecord>? TelemetryReceived;
    public event Action<CommandResult>? CommandCompleted;

    public SCADAController(
        IMessageBus bus,
        IEnumerable<IMonitoredDevice> devices,
        ILoggingGuard? logging = null)
    {
        ArgumentNullException.ThrowIfNull(bus);
        ArgumentNullException.ThrowIfNull(devices);

        _bus = bus;
        _logging = logging;
        _devices = new Dictionary<string, IMonitoredDevice>(
            StringComparer.Ordinal);

        foreach (var device in devices)
        {
            ArgumentNullException.ThrowIfNull(device);

            if (string.IsNullOrWhiteSpace(device.DeviceId))
            {
                throw new ArgumentException(
                    "Every device must have a non-empty DeviceId.",
                    nameof(devices));
            }

            if (!_devices.TryAdd(device.DeviceId, device))
            {
                throw new ArgumentException(
                    $"Duplicate device ID: {device.DeviceId}.",
                    nameof(devices));
            }
        }

        _telemetrySubscription =
            _bus.Subscribe<TelemetryRecord>(OnTelemetry);

        _resultSubscription =
            _bus.Subscribe<CommandResult>(OnResult);
    }

    public void PollOnce()
    {
        ObjectDisposedException.ThrowIf(_disposed, this);
        if (_logging is { CanOperate: false })
            throw new AggregateException(new InvalidOperationException(
                "Polling is paused until logging is ready: " + _logging.Error));

        // Attempt every device even if one device or subscriber throws.
        List<Exception> errors = new();

        foreach (var device in _devices.Values)
        {
            try
            {
                device.Poll();
            }
            catch (Exception error)
            {
                errors.Add(new InvalidOperationException(
                    $"Polling failed for {device.DeviceId}.",
                    error));
            }
        }

        if (errors.Count > 0)
        {
            throw new AggregateException(errors).Flatten();
        }
    }

    public Guid SendCommand(
        string deviceId,
        string action,
        object? payload = null)
    {
        ObjectDisposedException.ThrowIf(_disposed, this);

        ArgumentException.ThrowIfNullOrWhiteSpace(deviceId);
        ArgumentException.ThrowIfNullOrWhiteSpace(action);

        var command = new ControlCommand
        {
            Source = nameof(SCADAController),
            DeviceId = deviceId,
            CommandId = Guid.NewGuid(),
            Action = action,
            Payload = payload
        };

        if (_logging is { CanOperate: false })
        {
            // Do not publish a command that the devices could execute while logging is faulted.
            _bus.Publish(new CommandResult
            {
                Source = nameof(SCADAController), DeviceId = deviceId,
                CommandId = command.CommandId, Action = action, Accepted = false,
                Reason = "Actions are paused until logging is ready: " + _logging.Error
            });
            return command.CommandId;
        }

        string? rejection = null;

        if (!_devices.TryGetValue(deviceId, out var device))
        {
            rejection = $"Unknown device: {deviceId}.";
        }
        else if (device is not IControllableDevice)
        {
            rejection = $"{deviceId} is a read-only device.";
        }

        // Registered controllable devices validate their own supported
        // actions, payloads and availability, and publish their results.
        //
        // This controller and all devices must share the same bus.
        // Only registered devices should be attached to that bus.
        List<Exception> errors = new();

        try
        {
            _bus.Publish(command);
        }
        catch (Exception error)
        {
            errors.Add(error);
        }

        if (rejection is not null)
        {
            var result = new CommandResult
            {
                Source = nameof(SCADAController),
                DeviceId = deviceId,
                CommandId = command.CommandId,
                Action = action,
                Accepted = false,
                Reason = rejection,
                ControlState = ""
            };

            try
            {
                _bus.Publish(result);
            }
            catch (Exception error)
            {
                errors.Add(error);
            }
        }

        if (errors.Count > 0)
        {
            throw new AggregateException(errors).Flatten();
        }

        return command.CommandId;
    }

    public TelemetryRecord? GetLatestTelemetry(string deviceId)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(deviceId);

        lock (_lock)
        {
            return _latestTelemetry.TryGetValue(deviceId, out var record)
                ? record
                : null;
        }
    }

    private void OnTelemetry(TelemetryRecord record)
    {
        if (record.DeviceId is null
            || !_devices.ContainsKey(record.DeviceId))
        {
            return;
        }

        lock (_lock)
        {
            if (record.UpdateSequence > 0)
            {
                if (_updateSequences.TryGetValue(record.DeviceId, out var previous)
                    && record.UpdateSequence <= previous)
                    return;
                _updateSequences[record.DeviceId] = record.UpdateSequence;
            }
            _latestTelemetry[record.DeviceId] = record;
        }

        TelemetryReceived?.Invoke(record);
    }

    private void OnResult(CommandResult result)
    {
        CommandCompleted?.Invoke(result);
    }

    public void Dispose()
    {
        if (_disposed)
        {
            return;
        }

        _disposed = true;
        _telemetrySubscription.Dispose();
        _resultSubscription.Dispose();

        // The application owns the devices, input source and bus.
        // This controller only releases its own subscriptions.
    }
}
