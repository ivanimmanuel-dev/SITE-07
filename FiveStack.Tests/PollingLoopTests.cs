using FiveStack.Controllers;

namespace FiveStack.Tests;

[TestClass]
public sealed class PollingLoopTests
{
    private static readonly TimeSpan Fast = TimeSpan.FromMilliseconds(1);

    [TestMethod]
    public async Task RunsTheRequestedNumberOfCycles()
    {
        int polls = 0;

        await PollingLoop.RunAsync(() => polls++, Fast, cycles: 5, onError: _ => { });

        Assert.AreEqual(5, polls);
    }

    [TestMethod]
    public async Task ErrorsAreReportedOneByOne_AndLaterCyclesStillRun()
    {
        int polls = 0;
        var errors = new List<string>();

        await PollingLoop.RunAsync(
            () =>
            {
                polls++;
                if (polls == 2)
                {
                    throw new AggregateException(new InvalidOperationException("first"), new InvalidOperationException("second"));
                }
            },
            Fast,
            cycles: 4,
            onError: e => errors.Add(e.Message));

        Assert.AreEqual(4, polls);
        CollectionAssert.AreEqual(new[] { "first", "second" }, errors);
    }

    [TestMethod]
    public async Task NestedAggregateExceptions_AreFlattenedIntoSingleErrors()
    {
        var errors = new List<string>();

        await PollingLoop.RunAsync(
            () => throw new AggregateException(new AggregateException(new InvalidOperationException("deep"))),
            Fast,
            cycles: 1,
            onError: e => errors.Add(e.Message));

        CollectionAssert.AreEqual(new[] { "deep" }, errors);
    }

    [TestMethod]
    public async Task CancellationStopsTheLoop()
    {
        using var cancellation = new CancellationTokenSource();
        int polls = 0;

        await PollingLoop.RunAsync(
            () =>
            {
                if (++polls == 3) cancellation.Cancel();
            },
            Fast,
            cycles: null,
            onError: _ => { },
            cancellation.Token);

        Assert.AreEqual(3, polls);
    }

    [TestMethod]
    public async Task CancelledBeforeStart_PollsNothing()
    {
        using var cancellation = new CancellationTokenSource();
        cancellation.Cancel();
        int polls = 0;

        await PollingLoop.RunAsync(() => polls++, Fast, cycles: 5, onError: _ => { }, cancellation.Token);

        Assert.AreEqual(0, polls);
    }

    [TestMethod]
    public async Task OtherExceptions_AreNotHidden()
    {
        await Assert.ThrowsAsync<ObjectDisposedException>(() =>
            PollingLoop.RunAsync(() => throw new ObjectDisposedException("controller"), Fast, cycles: 3, onError: _ => { }));
    }

    [TestMethod]
    public async Task CyclesNeverOverlap()
    {
        int running = 0;
        int maxRunning = 0;

        await PollingLoop.RunAsync(
            () =>
            {
                int now = Interlocked.Increment(ref running);
                maxRunning = Math.Max(maxRunning, now);
                Thread.Sleep(5);
                Interlocked.Decrement(ref running);
            },
            Fast,
            cycles: 5,
            onError: _ => { });

        Assert.AreEqual(1, maxRunning);
    }

    [TestMethod]
    public async Task NullArguments_Throw()
    {
        await Assert.ThrowsAsync<ArgumentNullException>(() => PollingLoop.RunAsync(null!, Fast, 1, _ => { }));
        await Assert.ThrowsAsync<ArgumentNullException>(() => PollingLoop.RunAsync(() => { }, Fast, 1, null!));
    }
}
