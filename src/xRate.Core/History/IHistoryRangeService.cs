using xRate.Core.Currencies;

namespace xRate.Core.History;

/// <summary>
/// Series over a free range (phase 7b §2.6, "Custom"): from &lt; to ≤ today, from ≥ Jan 4, 1999;
/// daily step up to 366 days, weekly up to 5 years, monthly beyond.
/// </summary>
public interface IHistoryRangeService
{
    /// <summary>Series of the range; null when no data is available. Never throws, except <see cref="OperationCanceledException"/>.</summary>
    Task<RateSeries?> GetRangeAsync(CurrencyCode @base, CurrencyCode quote, DateOnly from, DateOnly to, HistoryDetail detail, CancellationToken ct);

    /// <summary>
    /// Phase 11 (Compare mode, Custom range or zoom): series of several pairs of <paramref name="base"/> over the same
    /// range, per quote code (uppercase, case-insensitive keys); quotes without data, equal to the base or an invalid
    /// range are absent (empty result). Never throws, except <see cref="OperationCanceledException"/>.
    /// </summary>
    Task<IReadOnlyDictionary<string, RateSeries>> GetManyAsync(
        CurrencyCode @base, IReadOnlyCollection<CurrencyCode> quotes, DateOnly from, DateOnly to, HistoryDetail detail, CancellationToken ct);
}
