using xRate.Core.Currencies;
using xRate.Core.Settings;

namespace xRate.Core.History;

/// <summary>Rate history with a local cache (history/*.json).</summary>
public interface IHistoryService
{
    /// <summary>Series of one pair for the chart. Null when no data is available (neither network nor cache).</summary>
    Task<RateSeries?> GetSeriesAsync(CurrencyCode @base, CurrencyCode quote, HistoryRange range, CancellationToken ct);

    /// <summary>7-day series per quote code (uppercase) for the sparklines; quotes without data are absent.</summary>
    Task<IReadOnlyDictionary<string, RateSeries>> GetSparklinesAsync(CurrencyCode @base, IReadOnlyCollection<CurrencyCode> quotes, CancellationToken ct);

    /// <summary>
    /// Sparkline series of <paramref name="period"/> per quote code (uppercase); quotes without data are absent.
    /// One week: same as <see cref="GetSparklinesAsync(CurrencyCode, IReadOnlyCollection{CurrencyCode}, CancellationToken)"/>.
    /// Longer periods: daily series of the matching <see cref="HistoryRange"/> (shared history cache), downsampled by
    /// <see cref="HistoryService"/> for the mini curve. Default implementation: <see cref="GetSeriesManyAsync"/>.
    /// </summary>
    Task<IReadOnlyDictionary<string, RateSeries>> GetSparklinesAsync(
        CurrencyCode @base, IReadOnlyCollection<CurrencyCode> quotes, TrendPeriod period, CancellationToken ct) =>
        period.OrDefault() == TrendPeriod.Week
            ? GetSparklinesAsync(@base, quotes, ct)
            : GetSeriesManyAsync(@base, quotes, period.ToHistoryRange(), ct);

    /// <summary>
    /// Compare mode: series of several pairs on the same <paramref name="range"/>, per quote code (uppercase);
    /// quotes without data (or equal to the base) are absent. Never throws for a missing series.
    /// </summary>
    Task<IReadOnlyDictionary<string, RateSeries>> GetSeriesManyAsync(
        CurrencyCode @base, IReadOnlyCollection<CurrencyCode> quotes, HistoryRange range, CancellationToken ct);
}
