using xRate.Core.Currencies;
using xRate.Core.Rates;

namespace xRate.Core.History;

/// <summary>
/// Optional extension of <see cref="IRateProvider"/>: several quotes of one base in a single request
/// (Frankfurter <c>rates?from=&amp;to=&amp;base=&amp;quotes=A,B,C</c>, see docs/v2/api-notes.md §3).
/// <see cref="HistoryService"/> uses it for the sparklines when the provider implements it, and falls back
/// to one <see cref="IRateProvider.GetSeriesAsync"/> call per quote otherwise (parallel requests).
/// No provider implements it yet: the sparklines currently issue N requests in parallel.
/// </summary>
public interface IMultiSeriesProvider
{
    /// <summary>
    /// Time series of several pairs sharing <paramref name="base"/> between two dates (inclusive).
    /// </summary>
    /// <param name="base">Base currency.</param>
    /// <param name="quotes">Quote currencies, already validated, deduplicated and sorted (stable URL for the CDN cache).</param>
    /// <param name="from">First date; the first point may be earlier (value carried over by the API).</param>
    /// <param name="to">Last date (today: the series usually stops the day before).</param>
    /// <param name="grouping">Granularity.</param>
    /// <param name="ct">Cancellation.</param>
    /// <returns>
    /// Series per quote code (uppercase); quotes without data are absent (or have no points).
    /// Null on failure (network, HTTP error, unsupported).
    /// </returns>
    Task<IReadOnlyDictionary<string, RateSeries>?> GetMultiSeriesAsync(
        CurrencyCode @base,
        IReadOnlyCollection<CurrencyCode> quotes,
        DateOnly from,
        DateOnly to,
        SeriesGrouping grouping,
        CancellationToken ct);
}
