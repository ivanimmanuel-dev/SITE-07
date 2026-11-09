namespace FiveStack.Controllers;

// Calls PollOnce once per interval (REQ-FUN-002). Cycles run one after another and never
// overlap. PollOnce polls every device and then throws one AggregateException, so the loop
// reports each error and carries on with the next cycle.
public static class PollingLoop
{
    public static async Task RunAsync(
        Action pollOnce,
        TimeSpan interval,
        int? cycles,
        Action<Exception> onError,
        CancellationToken cancellation = default)
    {
        ArgumentNullException.ThrowIfNull(pollOnce);
        ArgumentNullException.ThrowIfNull(onError);

        using var timer = new PeriodicTimer(interval);
        int completed = 0;

        while (!cancellation.IsCancellationRequested)
        {
            try
            {
                pollOnce();
            }
            catch (AggregateException error)
            {
                foreach (var failure in error.Flatten().InnerExceptions)
                {
                    onError(failure);
                }
            }

            completed++;
            if (cycles is int limit && completed >= limit)
            {
                return;
            }

            try
            {
                if (!await timer.WaitForNextTickAsync(cancellation))
                {
                    return;
                }
            }
            catch (OperationCanceledException)
            {
                return;
            }
        }
    }
}
