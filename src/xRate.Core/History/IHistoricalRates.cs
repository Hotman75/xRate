using xRate.Core.Currencies;

namespace xRate.Core.History;

/// <summary>
/// Rates at a past date (phase 7b §2.2): last rate published on or before the date, within a 10-day window.
/// <b>Never falls back to the current rate</b>: no rate = null. Kept in memory only.
/// </summary>
public interface IHistoricalRates
{
    /// <summary>
    /// Rate of 1 <paramref name="base"/> in <paramref name="quote"/> at <paramref name="date"/>; null when unknown
    /// (no rate in the window, source unavailable). Never throws, except <see cref="OperationCanceledException"/>.
    /// </summary>
    Task<HistoricalRate?> GetRateAsync(CurrencyCode @base, CurrencyCode quote, DateOnly date, CancellationToken ct);

    /// <summary>Same rate when already in memory; null otherwise (no network call).</summary>
    HistoricalRate? TryGetCached(CurrencyCode @base, CurrencyCode quote, DateOnly date);
}
