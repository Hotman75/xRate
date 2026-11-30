using xRate.Core.Currencies;

namespace xRate.Core.History;

/// <summary>Rate history with a local cache (history/*.json).</summary>
public interface IHistoryService
{
    /// <summary>Series of one pair for the chart. Null when no data is available (neither network nor cache).</summary>
    Task<RateSeries?> GetSeriesAsync(CurrencyCode @base, CurrencyCode quote, HistoryRange range, CancellationToken ct);

    /// <summary>7-day series per quote code (uppercase) for the sparklines; quotes without data are absent.</summary>
    Task<IReadOnlyDictionary<string, RateSeries>> GetSparklinesAsync(CurrencyCode @base, IReadOnlyCollection<CurrencyCode> quotes, CancellationToken ct);
}
