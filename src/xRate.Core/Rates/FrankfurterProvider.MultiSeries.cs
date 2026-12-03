using xRate.Core.Currencies;
using xRate.Core.History;
using xRate.Core.Services;

namespace xRate.Core.Rates;

/// <summary>
/// Grouped series (phase 11, <see cref="IMultiSeriesProvider"/>): <c>rates?from=&amp;to=&amp;base=&amp;quotes=A,B,C[&amp;group=month]</c>,
/// quotes validated, deduplicated and sorted (stable URL for the CDN cache).
/// <list type="bullet">
/// <item>No retry after a 422: the whole request fails (null) and <see cref="HistoryService"/> falls back to one request
/// per pair, where each unknown code is "no data".</item>
/// <item>200 <c>[]</c>, invalid base or inverted range: no data (empty result, not null).</item>
/// <item>Daily series stopping the day before <c>to</c> are completed with the latest rates (one request for all).</item>
/// </list>
/// </summary>
public sealed partial class FrankfurterProvider
{
    public async Task<IReadOnlyDictionary<string, RateSeries>?> GetMultiSeriesAsync(
        CurrencyCode @base,
        IReadOnlyCollection<CurrencyCode> quotes,
        DateOnly from,
        DateOnly to,
        SeriesGrouping grouping,
        CancellationToken ct)
    {
        var result = new Dictionary<string, RateSeries>(StringComparer.OrdinalIgnoreCase);
        if (quotes is null || from > to || !CurrencyService.IsValidCurrencyCode(@base.Value)) return result;

        var sorted = SortedValidQuotes(@base, quotes);
        if (sorted.Count == 0) return result;

        var timeout = grouping == SeriesGrouping.Week ? WeeklySeriesTimeout : SeriesTimeout;
        var response = await GetRatesAsync(FrankfurterQuery.MultiSeries(@base, sorted, from, to, grouping), timeout, isLatest: false, ct).ConfigureAwait(false);
        if (response.Status != ProviderStatus.Ok) return response.IsEmpty ? result : null;

        var byQuote = new Dictionary<string, SortedDictionary<DateOnly, double>>(StringComparer.Ordinal);
        foreach (var code in sorted)
        {
            var byDate = new SortedDictionary<DateOnly, double>();
            AddPoints(byDate, response.Rows!, CurrencyCode.Parse(code), after: DateOnly.MinValue, to);
            if (byDate.Count > 0) byQuote[code] = byDate;
        }

        if (grouping == SeriesGrouping.Day) await CompleteManyWithLatestAsync(@base, to, byQuote, ct).ConfigureAwait(false);

        foreach (var (code, byDate) in byQuote)
        {
            var points = byDate.Select(p => new RatePoint(p.Key, p.Value)).ToArray();
            result[code] = new RateSeries(@base, CurrencyCode.Parse(code), points, IsStale: false);
        }
        return result;
    }

    /// <summary>Valid codes other than the base, uppercase, distinct, sorted (ordinal).</summary>
    private static List<string> SortedValidQuotes(CurrencyCode @base, IReadOnlyCollection<CurrencyCode> quotes)
    {
        var sorted = new List<string>(quotes.Count);
        foreach (var quote in quotes)
        {
            if (quote.IsEmpty || quote.Value == @base.Value || !CurrencyService.IsValidCurrencyCode(quote.Value)) continue;
            if (!sorted.Contains(quote.Value)) sorted.Add(quote.Value);
        }
        sorted.Sort(StringComparer.Ordinal);
        return sorted;
    }

    /// <summary>
    /// Same rule as <see cref="CompleteWithLatestAsync"/> for several quotes: one latest request for the quotes whose
    /// series stops before <paramref name="to"/>. Best effort.
    /// </summary>
    private async Task CompleteManyWithLatestAsync(
        CurrencyCode @base, DateOnly to, Dictionary<string, SortedDictionary<DateOnly, double>> byQuote, CancellationToken ct)
    {
        var today = DateOnly.FromDateTime(_timeProvider.GetUtcNow().UtcDateTime);
        if (to < today.AddDays(-1)) return;

        var lagging = byQuote.Where(kv => kv.Value.Keys.Last() < to).Select(kv => kv.Key).Order(StringComparer.Ordinal).ToList();
        if (lagging.Count == 0) return;

        var latest = await GetRatesAsync(FrankfurterQuery.Latest(@base, lagging), LatestTimeout, isLatest: true, ct).ConfigureAwait(false);
        if (latest.Status != ProviderStatus.Ok) return;

        foreach (var code in lagging)
        {
            var byDate = byQuote[code];
            AddPoints(byDate, latest.Rows!, CurrencyCode.Parse(code), after: byDate.Keys.Last(), to);
        }
    }
}
