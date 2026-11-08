namespace FiveStack.Messaging;

public sealed class MessageBus : IMessageBus, IDisposable
{
    // How many publications the current thread is delivering. Lets a handler that
    // publishes again, or disposes the bus, avoid waiting on itself.
    [ThreadStatic]
    private static int _deliveryDepth;

    private readonly object _lock = new();
    private readonly Dictionary<Type, List<Subscription>> _subscriptions = new();
    private int _inFlight;
    private bool _closing;

    public IDisposable Subscribe<T>(Action<T> handler) where T : Message
    {
        ArgumentNullException.ThrowIfNull(handler);

        var subscription = new Subscription(this, typeof(T), message => handler((T)message));
        lock (_lock)
        {
            ObjectDisposedException.ThrowIf(_closing, this);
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
            // A delivery already in progress may finish publishing while the bus closes.
            ObjectDisposedException.ThrowIf(_closing && _deliveryDepth == 0, this);
            if (!_subscriptions.TryGetValue(message.GetType(), out var list))
            {
                return;
            }
            snapshot = list.ToArray();
            _inFlight++;
        }

        _deliveryDepth++;
        try
        {
            Deliver(snapshot, message);
        }
        finally
        {
            _deliveryDepth--;
            lock (_lock)
            {
                _inFlight--;
                if (_inFlight == 0)
                {
                    Monitor.PulseAll(_lock);
                }
            }
        }
    }

    // Stops new publications, waits for deliveries in progress to finish, then removes every subscription.
    public void Dispose()
    {
        lock (_lock)
        {
            _closing = true;
            // A handler disposing the bus cannot wait for its own delivery.
            if (_deliveryDepth == 0)
            {
                while (_inFlight > 0)
                {
                    Monitor.Wait(_lock);
                }
            }
            _subscriptions.Clear();
        }
    }

    private static void Deliver(Subscription[] snapshot, Message message)
    {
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
