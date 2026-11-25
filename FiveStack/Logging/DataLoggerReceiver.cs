using FiveStack.Messaging;

namespace FiveStack.Logging;

/// <summary>Receives all four message types on the application's shared bus.</summary>
public sealed class DataLoggerReceiver : IDisposable
{
    private readonly object _gate = new();
    private readonly Queue<ReceivedMessage> _pending = new();
    private readonly List<IDisposable> _subscriptions = new();
    private bool _closed;
    internal event Action? MessageReceived;

    public DataLoggerReceiver(IMessageBus bus)
    {
        ArgumentNullException.ThrowIfNull(bus);
        try
        {
            _subscriptions.Add(bus.Subscribe<TelemetryRecord>(Receive));
            _subscriptions.Add(bus.Subscribe<ControlCommand>(Receive));
            _subscriptions.Add(bus.Subscribe<CommandResult>(Receive));
            _subscriptions.Add(bus.Subscribe<AlarmEvent>(Receive));
        }
        catch
        {
            Dispose();
            throw;
        }
    }

    public int PendingCount { get { lock (_gate) return _pending.Count; } }
    public IReadOnlyList<ReceivedMessage> GetPendingMessages()
    {
        lock (_gate) return Array.AsReadOnly(_pending.ToArray());
    }

    private void Receive(Message message)
    {
        lock (_gate)
        {
            if (_closed) return;
            _pending.Enqueue(ReceivedMessage.Capture(message));
        }
        MessageReceived?.Invoke();
    }

    // Persistence removes only the head it has successfully saved.
    internal bool TryPeek(out ReceivedMessage? message)
    {
        lock (_gate) return _pending.TryPeek(out message);
    }

    internal void Acknowledge(ReceivedMessage message)
    {
        lock (_gate)
        {
            if (_pending.TryPeek(out var head) && ReferenceEquals(head, message))
                _pending.Dequeue();
            else
                throw new InvalidOperationException("Only the saved queue head may be acknowledged.");
        }
    }

    internal bool TryCloseIfEmpty()
    {
        lock (_gate)
        {
            if (_pending.Count != 0) return false;
            _closed = true;
        }
        Unsubscribe();
        return true;
    }

    public void Dispose()
    {
        lock (_gate) _closed = true;
        Unsubscribe();
        // Keep snapshots available for callers; disposing a receiver is not a save.
    }

    private void Unsubscribe()
    {
        foreach (var subscription in _subscriptions) subscription.Dispose();
    }
}
