using System.Threading.Channels;
using FiveStack.Messaging;

namespace FiveStack.Logging;

/// <summary>Queues bus messages immediately; all SQLite I/O runs on one worker.</summary>
public sealed class DataLogger : ILoggingGuard, IAsyncDisposable
{
    private enum WorkKind { Wake, Flush, Retry, Close }
    private sealed record Work(WorkKind Kind, TaskCompletionSource<bool>? Completion = null);
    private readonly Channel<Work> _work = Channel.CreateUnbounded<Work>(new UnboundedChannelOptions
    {
        SingleReader = true, AllowSynchronousContinuations = false
    });
    private readonly DataLoggerReceiver _receiver;
    private readonly IMessageStore _store;
    private readonly Task _worker;
    private volatile bool _ready;
    private volatile bool _closed;
    private volatile Exception? _error;

    public DataLogger(IMessageBus bus, IMessageStore store)
    {
        ArgumentNullException.ThrowIfNull(store);
        _store = store;
        _receiver = new DataLoggerReceiver(bus);
        _receiver.MessageReceived += Signal;
        Signal();
        _worker = Task.Run(RunAsync);
    }

    public bool CanOperate => _ready && _error is null && !_closed;
    public string? Error => _error?.Message;
    public int PendingCount => _receiver.PendingCount;
    public bool CanClose => PendingCount == 0;
    public LoggingStatus Status => new(_ready, Error, PendingCount, _closed);
    public Exception? LastNotificationError { get; private set; }
    public event Action<LoggingStatus>? StatusChanged;

    public Task<bool> FlushAsync() => Request(WorkKind.Flush);
    public Task<bool> RetryAsync() => Request(WorkKind.Retry);
    public Task<bool> TryCloseAsync() => Request(WorkKind.Close);

    private void Signal() => _work.Writer.TryWrite(new Work(WorkKind.Wake));

    private Task<bool> Request(WorkKind kind)
    {
        if (_closed)
            return kind == WorkKind.Close ? Task.FromResult(true)
                : Task.FromException<bool>(new ObjectDisposedException(nameof(DataLogger)));
        var completion = new TaskCompletionSource<bool>(TaskCreationOptions.RunContinuationsAsynchronously);
        if (!_work.Writer.TryWrite(new Work(kind, completion)))
            completion.TrySetException(new ObjectDisposedException(nameof(DataLogger)));
        return completion.Task;
    }

    private void Initialize()
    {
        _ready = false;
        try
        {
            _store.Initialize();
            _error = null;
        }
        catch (Exception error)
        {
            _ready = false;
            _error = error;
        }
    }

    private async Task RunAsync()
    {
        Initialize();
        Notify();
        await foreach (var work in _work.Reader.ReadAllAsync())
        {
            if (_closed)
            {
                if (work.Kind == WorkKind.Close) work.Completion?.TrySetResult(true);
                else work.Completion?.TrySetException(new ObjectDisposedException(nameof(DataLogger)));
                continue;
            }

            if (work.Kind == WorkKind.Retry) Initialize();
            if (_error is null)
            {
                try
                {
                    while (_receiver.TryPeek(out var message))
                    {
                        _store.Write(message!);
                        _receiver.Acknowledge(message!);
                    }
                }
                catch (Exception error)
                {
                    _error = error;
                    // The failing head and all later messages stay pending until explicit retry.
                }
            }

            bool succeeded = _error is null && PendingCount == 0;
            _ready = succeeded;
            if (work.Kind == WorkKind.Close)
            {
                // A failure with pending data refuses close and leaves reception/retry alive.
                succeeded = _receiver.TryCloseIfEmpty();
                if (succeeded)
                {
                    _closed = true;
                    _work.Writer.TryComplete();
                    _store.Dispose();
                }
            }
            Notify();
            work.Completion?.TrySetResult(succeeded);
        }
    }

    private void Notify()
    {
        // Notification is out-of-band: never publish a logging status onto the logged bus.
        foreach (var handler in StatusChanged?.GetInvocationList() ?? [])
        {
            try { ((Action<LoggingStatus>)handler)(Status); }
            catch (Exception error) { LastNotificationError = error; }
        }
    }

    public async ValueTask DisposeAsync()
    {
        if (!await TryCloseAsync().ConfigureAwait(false))
            throw new InvalidOperationException("Logging has pending writes. Restore storage and retry before closing.");
        await _worker.ConfigureAwait(false);
    }
}
