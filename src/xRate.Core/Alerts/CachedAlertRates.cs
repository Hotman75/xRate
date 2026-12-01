using xRate.Core.Services;

namespace xRate.Core.Alerts;

/// <summary>
/// Rate source of <see cref="AlertChecker"/> reading the shared rates cache only (no network call):
/// used by the app after each successful sync and by the background task after its own refresh.
/// </summary>
public static class CachedAlertRates
{
    /// <summary>
    /// Rates of 1 <c>base</c> in each of the <c>quotes</c> from <see cref="IRatesService.GetCachedRates"/>
    /// (synchronous). Quotes missing from the cache are absent; null when none is available.
    /// </summary>
    public static Func<string, IReadOnlyCollection<string>, CancellationToken, Task<IReadOnlyDictionary<string, double>?>> From(
        IRatesService rates)
    {
        ArgumentNullException.ThrowIfNull(rates);

        return (@base, quotes, ct) =>
        {
            if (ct.IsCancellationRequested) return Task.FromCanceled<IReadOnlyDictionary<string, double>?>(ct);

            var cached = rates.GetCachedRates(@base, quotes);
            return Task.FromResult<IReadOnlyDictionary<string, double>?>(cached.Count == 0 ? null : cached);
        };
    }
}
