using xRate.Core.Currencies;

namespace xRate.Core.History;

/// <summary>
/// Several pairs of one base over one free range (phase 11: Compare mode with a Custom range or a zoom).
/// <list type="bullet">
/// <item>Pairs already in memory are served from the LRU cache.</item>
/// <item>Two or more missing pairs and a provider implementing <see cref="IMultiSeriesProvider"/>: one grouped request
/// (same step as <see cref="GroupingFor"/>); each answered pair is cached like a single range, so a later
/// <see cref="GetRangeAsync"/> of the same pair (export) needs no download. A pair absent from a successful grouped
/// answer goes through <see cref="GetRangeAsync"/> (no data only when that request confirms it).</item>
/// <item>Grouped request null or failed, or a single missing pair: <see cref="GetRangeAsync"/> per pair, in parallel.</item>
/// </list>
/// </summary>
public sealed partial class HistoryRangeService
{
    private readonly InFlightRequests<Dictionary<string, RateSeries?>?> _groupRequests = new();

    public async Task<IReadOnlyDictionary<string, RateSeries>> GetManyAsync(
        CurrencyCode @base, IReadOnlyCollection<CurrencyCode> quotes, DateOnly from, DateOnly to, HistoryDetail detail, CancellationToken ct)
    {
        ct.ThrowIfCancellationRequested();
        var result = new Dictionary<string, RateSeries>(StringComparer.OrdinalIgnoreCase);
        if (@base.IsEmpty || quotes is null || !Enum.IsDefined(detail) || !IsValidRange(from, to)) return result;

        var sorted = quotes
            .Where(q => !q.IsEmpty && q != @base)
            .Distinct()
            .OrderBy(q => q.Value, StringComparer.Ordinal)
            .ToList();
        if (sorted.Count == 0) return result;

        var missing = sorted.Where(q => !_cache.TryGet(CacheKey(@base, q, from, to), out _)).ToList();
        Dictionary<string, RateSeries?>? grouped = null;
        if (missing.Count > 1 && _provider is IMultiSeriesProvider multi)
        {
            string key = $"{@base.Value}|{string.Join(',', missing.Select(q => q.Value))}|{from.DayNumber}|{to.DayNumber}";
            try
            {
                grouped = await _groupRequests.GetOrStart(key, () => FetchGroupedAsync(multi, @base, missing, from, to)).WaitAsync(ct).ConfigureAwait(false);
            }
            catch (OperationCanceledException) when (ct.IsCancellationRequested)
            {
                throw;
            }
            catch (Exception ex)
            {
                System.Diagnostics.Debug.WriteLine($"HistoryRangeService: grouped {@base} failed: {ex.Message}");
            }
        }

        var pending = new List<(CurrencyCode Quote, Task<RateSeries?> Series)>(sorted.Count);
        foreach (var quote in sorted)
        {
            if (grouped is not null && grouped.TryGetValue(quote.Value, out var answered) && answered is not null)
            {
                result[quote.Value] = ForDetail(answered, detail);
                continue;
            }
            // Cached, not grouped, or missing from the grouped answer: single-pair request (confirms "no data").
            pending.Add((quote, GetRangeAsync(@base, quote, from, to, detail, ct)));
        }

        await Task.WhenAll(pending.Select(p => p.Series)).ConfigureAwait(false);
        foreach (var (quote, task) in pending)
        {
            if (task.Result is { } series) result[quote.Value] = series;
        }
        return result;
    }

    /// <summary>
    /// Complete series per requested quote (null value = missing from the answer: the caller asks that pair alone), or
    /// null when the grouped request failed or is not supported (the caller falls back to one request per pair).
    /// </summary>
    private async Task<Dictionary<string, RateSeries?>?> FetchGroupedAsync(
        IMultiSeriesProvider multi, CurrencyCode @base, List<CurrencyCode> quotes, DateOnly from, DateOnly to)
    {
        IReadOnlyDictionary<string, RateSeries>? grouped;
        try
        {
            grouped = await multi.GetMultiSeriesAsync(@base, quotes, from, to, GroupingFor(from, to), CancellationToken.None).ConfigureAwait(false);
        }
        catch (Exception ex)
        {
            System.Diagnostics.Debug.WriteLine($"HistoryRangeService: grouped request failed for {@base}: {ex.Message}");
            return null;
        }
        if (grouped is null) return null;

        var result = new Dictionary<string, RateSeries?>(StringComparer.OrdinalIgnoreCase);
        foreach (var quote in quotes)
        {
            result[quote.Value] = grouped.TryGetValue(quote.Value, out var series) && series?.Points is { } points
                ? Complete(@base, quote, points, from, to)
                : null;
        }
        return result;
    }
}
