using xRate.Core.Currencies;
using xRate.Core.Rates;

namespace xRate.Core.History;

/// <summary>
/// Several series of one base (phase 11, Compare mode) and the grouped download shared with the sparklines.
/// <list type="bullet">
/// <item>Each quote gets the same plan as <see cref="GetSeriesAsync"/> (same cache, same incremental download). Quotes
/// with an identical plan (usually all of them) share one grouped request; a quote alone in its plan uses the
/// single-pair request.</item>
/// <item>Grouped request failed (null) or not supported: one request per quote, in parallel (the fallback source
/// keeps serving the pairs, PHASE11 §2.2).</item>
/// <item>Quote missing from a successful grouped answer: single-pair request; "no data" only when it confirms it.</item>
/// </list>
/// </summary>
public sealed partial class HistoryService
{
    public async Task<IReadOnlyDictionary<string, RateSeries>> GetSeriesManyAsync(
        CurrencyCode @base, IReadOnlyCollection<CurrencyCode> quotes, HistoryRange range, CancellationToken ct)
    {
        var empty = new Dictionary<string, RateSeries>(StringComparer.OrdinalIgnoreCase);
        if (@base.IsEmpty || quotes is null || !Enum.IsDefined(range)) return empty;

        var sorted = SortedQuotes(@base, quotes);
        if (sorted.Count == 0) return empty;

        try
        {
            string key = $"{@base.Value}|{string.Join(',', sorted.Select(q => q.Value))}|{range}";
            var shared = _manyRequests.GetOrStart(key, () => LoadManyAsync(@base, sorted, range));
            return await shared.WaitAsync(ct).ConfigureAwait(false);
        }
        catch (Exception ex)
        {
            if (ex is not OperationCanceledException)
                System.Diagnostics.Debug.WriteLine($"HistoryService: series of {@base} {range} failed: {ex.Message}");
            return empty;
        }
    }

    private async Task<IReadOnlyDictionary<string, RateSeries>> LoadManyAsync(CurrencyCode @base, List<CurrencyCode> quotes, HistoryRange range)
    {
        await PurgeOnceAsync().ConfigureAwait(false);

        var now = _time.GetUtcNow();
        var today = Today(now);
        var grouping = range.Grouping();
        var from = range.From(today);

        var files = quotes.ToDictionary(q => q, q => _store.Load(@base, q));
        var planned = new List<(CurrencyCode Quote, FetchRange Plan)>();
        foreach (var quote in quotes)
        {
            var plan = HistoryFetchPlanner.Plan(SectionOf(files[quote], grouping), from, today, now, _options.RefreshInterval, grouping);
            if (plan is { } fetch) planned.Add((quote, fetch));
            else if (files[quote] is { } file) await StampAccessAsync(@base, quote, file, now).ConfigureAwait(false);
        }

        var downloads = planned
            .GroupBy(p => p.Plan)
            .Select(g => FetchGroupAsync(@base, [.. g.Select(p => p.Quote)], g.Key, grouping))
            .ToArray();
        var results = await Task.WhenAll(downloads).ConfigureAwait(false);

        var stale = new HashSet<CurrencyCode>();
        foreach (var (plan, groupQuotes, fetched) in results)
        {
            foreach (var quote in groupQuotes)
            {
                if (!fetched.TryGetValue(quote, out var points))
                {
                    stale.Add(quote);
                    continue;
                }
                files[quote] = await SaveMergedAsync(@base, quote, grouping, plan, points, today, now).ConfigureAwait(false);
            }
        }

        var result = new Dictionary<string, RateSeries>(StringComparer.OrdinalIgnoreCase);
        foreach (var quote in quotes)
        {
            if (ChartSeries(@base, quote, SectionOf(files[quote], grouping), from, stale.Contains(quote)) is { } series)
                result[quote.Value] = series;
        }
        return result;
    }

    /// <summary>Download of quotes sharing one plan: the single-pair request for a lone quote, else <see cref="FetchManyAsync"/>.</summary>
    private async Task<(FetchRange Plan, List<CurrencyCode> Quotes, Dictionary<CurrencyCode, IReadOnlyList<RatePoint>> Fetched)> FetchGroupAsync(
        CurrencyCode @base, List<CurrencyCode> quotes, FetchRange plan, SeriesGrouping grouping)
    {
        if (quotes.Count > 1) return (plan, quotes, await FetchManyAsync(@base, quotes, plan, grouping).ConfigureAwait(false));

        var fetched = new Dictionary<CurrencyCode, IReadOnlyList<RatePoint>>();
        if (await FetchPairAsync(@base, quotes[0], plan, grouping).ConfigureAwait(false) is { } points) fetched[quotes[0]] = points;
        return (plan, quotes, fetched);
    }

    /// <summary>
    /// Downloaded points per quote: one grouped request when the provider implements <see cref="IMultiSeriesProvider"/>;
    /// otherwise, or when the grouped request fails (null, exception), one request per quote in parallel. A quote missing
    /// from a successful grouped answer goes through the single-pair request too.
    /// Quotes absent from the result failed; present with no points = no data (confirmed by a single-pair request).
    /// </summary>
    private async Task<Dictionary<CurrencyCode, IReadOnlyList<RatePoint>>> FetchManyAsync(
        CurrencyCode @base, List<CurrencyCode> quotes, FetchRange range, SeriesGrouping grouping)
    {
        var result = new Dictionary<CurrencyCode, IReadOnlyList<RatePoint>>();

        if (_provider is IMultiSeriesProvider multi)
        {
            IReadOnlyDictionary<string, RateSeries>? grouped;
            try
            {
                grouped = await multi.GetMultiSeriesAsync(@base, quotes, range.From, range.To, grouping, CancellationToken.None).ConfigureAwait(false);
            }
            catch (Exception ex)
            {
                System.Diagnostics.Debug.WriteLine($"HistoryService: grouped request failed for {@base}: {ex.Message}");
                grouped = null;
            }

            if (grouped is not null)
            {
                // A quote absent from a successful grouped answer (or without points) is not taken as "no data" yet:
                // the single-pair request confirms it ([] then) or fails (absent: stale cache kept).
                var unanswered = new List<CurrencyCode>();
                foreach (var quote in quotes)
                {
                    if (grouped.TryGetValue(quote.Value, out var series) && series?.Points is { Count: > 0 } points) result[quote] = points;
                    else unanswered.Add(quote);
                }
                await FetchPairsAsync(@base, unanswered, range, grouping, result).ConfigureAwait(false);
                return result;
            }
            System.Diagnostics.Debug.WriteLine($"HistoryService: grouped request unavailable for {@base}, one request per quote.");
        }

        await FetchPairsAsync(@base, quotes, range, grouping, result).ConfigureAwait(false);
        return result;
    }

    /// <summary>One single-pair request per quote, in parallel; answered quotes added to <paramref name="result"/>.</summary>
    private async Task FetchPairsAsync(
        CurrencyCode @base, List<CurrencyCode> quotes, FetchRange range, SeriesGrouping grouping, Dictionary<CurrencyCode, IReadOnlyList<RatePoint>> result)
    {
        if (quotes.Count == 0) return;
        var tasks = quotes.Select(q => FetchPairAsync(@base, q, range, grouping)).ToArray();
        var all = await Task.WhenAll(tasks).ConfigureAwait(false);
        for (int i = 0; i < quotes.Count; i++)
            if (all[i] is { } points) result[quotes[i]] = points;
    }

    /// <summary>Valid quotes other than the base, distinct, sorted (ordinal): stable keys and URLs.</summary>
    private static List<CurrencyCode> SortedQuotes(CurrencyCode @base, IReadOnlyCollection<CurrencyCode> quotes) =>
        quotes
            .Where(q => !q.IsEmpty && q != @base)
            .Distinct()
            .OrderBy(q => q.Value, StringComparer.Ordinal)
            .ToList();
}
