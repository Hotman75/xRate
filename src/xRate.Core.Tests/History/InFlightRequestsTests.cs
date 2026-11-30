using xRate.Core.History;

namespace xRate.Core.Tests.History;

public class InFlightRequestsTests
{
    [Fact]
    public async Task SameKeyWhileRunning_SharesOneOperation()
    {
        var requests = new InFlightRequests<int>();
        var gate = new TaskCompletionSource();
        int runs = 0;
        Func<Task<int>> op = async () =>
        {
            Interlocked.Increment(ref runs);
            await gate.Task;
            return 42;
        };

        var a = requests.GetOrStart("k", op);
        var b = requests.GetOrStart("k", op);
        var other = requests.GetOrStart("other", op);
        gate.SetResult();

        int[] results = await Task.WhenAll(a, b, other);
        Assert.Equal(new[] { 42, 42, 42 }, results);
        Assert.Equal(2, runs);
        Assert.Equal(0, requests.Count);
    }

    [Fact]
    public async Task BlockingOperation_DoesNotBlockTheCaller()
    {
        var requests = new InFlightRequests<int>();
        using var release = new ManualResetEventSlim();

        // Synchronous, blocking work before any await (file reads, purge): must not run on the caller.
        var task = requests.GetOrStart("k", () =>
        {
            release.Wait(TimeSpan.FromSeconds(10));
            return Task.FromResult(7);
        });

        Assert.False(task.IsCompleted);
        release.Set();
        Assert.Equal(7, await task);
    }

    [Fact]
    public async Task AfterCompletion_KeyIsReleased()
    {
        var requests = new InFlightRequests<int>();
        int runs = 0;

        await requests.GetOrStart("k", () => Task.FromResult(Interlocked.Increment(ref runs)));
        int second = await requests.GetOrStart("k", () => Task.FromResult(Interlocked.Increment(ref runs)));

        Assert.Equal(2, second);
    }

    [Fact]
    public async Task FailingOperation_PropagatesAndReleasesKey()
    {
        var requests = new InFlightRequests<int>();

        await Assert.ThrowsAsync<InvalidOperationException>(() =>
            requests.GetOrStart("k", () => throw new InvalidOperationException()));
        Assert.Equal(0, requests.Count);
    }
}
