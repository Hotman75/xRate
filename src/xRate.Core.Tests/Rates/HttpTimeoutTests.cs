using xRate.Core.Rates;

namespace xRate.Core.Tests.Rates;

/// <summary>Per-request timeout linked to the caller's token.</summary>
public class HttpTimeoutTests
{
    [Fact]
    public async Task Linked_CancelsAfterTimeout()
    {
        using var cts = HttpTimeout.Linked(TimeSpan.FromMilliseconds(20), CancellationToken.None);

        await Assert.ThrowsAnyAsync<OperationCanceledException>(
            () => Task.Delay(TimeSpan.FromSeconds(10), cts.Token));
        Assert.True(cts.IsCancellationRequested);
    }

    [Fact]
    public void Linked_CancelsWhenCallerCancels()
    {
        using var caller = new CancellationTokenSource();
        using var cts = HttpTimeout.Linked(TimeSpan.FromMinutes(5), caller.Token);

        Assert.False(cts.IsCancellationRequested);
        caller.Cancel();
        Assert.True(cts.IsCancellationRequested);
    }
}
