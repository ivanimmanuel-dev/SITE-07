namespace FiveStack.Messaging;

public sealed class MessageBus : IMessageBus, IDisposable
{
    private readonly object _lock = new();
    private readonly Dictionary<Type, List<Subscription>> _subscriptions = new();
    private bool _disposed;

    public IDisposable Subscribe<T>(Action<T> handler) where T : Message
    {
        ArgumentNullException.ThrowIfNull(handler);

        var subscription = new Subscription(this, typeof(T), message => handler((T)message));
        lock (_lock)
        {
            ObjectDisposedException.ThrowIf(_disposed, this);
            if (!_subscriptions.TryGetValue(subscription.MessageType, out var list))
            {
                list = new List<Subscription>();
                _subscriptions[subscription.MessageType] = list;
            }
            list.Add(subscription);
        }
        return subscription;
    }

    public void Publish<T>(T message) where T : Message
    {
        ArgumentNullException.ThrowIfNull(message);

        // Work from a copy so handlers can subscribe, unsubscribe or publish while we deliver.
        Subscription[] snapshot;
        lock (_lock)
        {
            ObjectDisposedException.ThrowIf(_disposed, this);
            if (!_subscriptions.TryGetValue(message.GetType(), out var list))
            {
                return;
            }
            snapshot = list.ToArray();
        }

        List<Exception>? errors = null;
        foreach (var subscription in snapshot)
        {
            try
            {
                subscription.Handler(message);
            }
            catch (Exception ex)
            {
                (errors ??= new List<Exception>()).Add(ex);
            }
        }

        if (errors != null)
        {
            throw new AggregateException("One or more message handlers failed.", errors);
        }
    }

    public void Dispose()
    {
        lock (_lock)
        {
            _disposed = true;
            _subscriptions.Clear();
        }
    }

    private void Remove(Subscription subscription)
    {
        lock (_lock)
        {
            if (_subscriptions.TryGetValue(subscription.MessageType, out var list))
            {
                list.Remove(subscription);
            }
        }
    }

    private sealed class Subscription : IDisposable
    {
        private readonly MessageBus _bus;

        public Subscription(MessageBus bus, Type messageType, Action<Message> handler)
        {
            _bus = bus;
            MessageType = messageType;
            Handler = handler;
        }

        public Type MessageType { get; }
        public Action<Message> Handler { get; }

        public void Dispose() => _bus.Remove(this);
    }
}
