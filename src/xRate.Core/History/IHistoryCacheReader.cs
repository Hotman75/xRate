using xRate.Core.Currencies;

namespace xRate.Core.History;

/// <summary>
/// Cache-only reads of the rate history (history/*.json): no network, no write, not even the last-access stamp.
/// For surfaces that must never trigger a download (Command Palette Dock). Never throws.
/// </summary>
public interface IHistoryCacheReader
{
    /// <summary>
    /// 7-day series per quote code (uppercase) from the local cache only, as <see cref="IHistoryService.GetSparklinesAsync"/>
    /// would show them; quotes without cached data are absent. A series whose cache is not fresh has
    /// <see cref="RateSeries.IsStale"/> = true. Synchronous file reads: call it off the UI thread.
    /// </summary>
    IReadOnlyDictionary<string, RateSeries> ReadCachedSparklines(CurrencyCode @base, IReadOnlyCollection<CurrencyCode> quotes);
}
