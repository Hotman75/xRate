using xRate.Core.Alerts;

namespace xRate.Presentation.Tests.Fakes;

/// <summary>Checker returning prepared hits (or a failure, or waiting for a gate).</summary>
internal sealed class FakeAlertChecker : IAlertChecker
{
    public IReadOnlyList<AlertHit> Hits { get; set; } = [];

    public Exception? Failure { get; set; }

    /// <summary>When set, CheckWithRatesAsync waits for it before returning <see cref="Hits"/>.</summary>
    public Task? Gate { get; set; }

    public int CallCount { get; private set; }

    public async Task<IReadOnlyList<AlertHit>> CheckWithRatesAsync(CancellationToken ct)
    {
        CallCount++;
        if (Gate is { } gate) await gate.ConfigureAwait(false);
        if (Failure is { } failure) throw failure;
        return Hits;
    }
}
