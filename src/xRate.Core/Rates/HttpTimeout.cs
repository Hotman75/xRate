namespace xRate.Core.Rates;

/// <summary>Per-request timeout linked to the caller's cancellation token.</summary>
internal static class HttpTimeout
{
    /// <summary>Token source cancelled by <paramref name="ct"/> or after <paramref name="timeout"/>.</summary>
    public static CancellationTokenSource Linked(TimeSpan timeout, CancellationToken ct)
    {
        var cts = CancellationTokenSource.CreateLinkedTokenSource(ct);
        cts.CancelAfter(timeout);
        return cts;
    }
}
