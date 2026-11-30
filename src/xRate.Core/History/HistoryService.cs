using xRate.Core.Charting;
using xRate.Core.Currencies;
using xRate.Core.Rates;

namespace xRate.Core.History;

/// <summary>
/// Rate history with a local cache (<see cref="HistoryStore"/>, history/{BASE}-{QUOTE}.json).
/// <list type="bullet">
/// <item>Cache first, then incremental download of the missing dates only (<see cref="HistoryFetchPlanner"/>).</item>
/// <item>1W / 1M / 1Y: daily points (1Y downsampled with <see cref="SeriesSampler"/> for display);
/// 5Y: monthly points (<c>group=month</c>).</item>
/// <item>Sparklines: one 7-day request per quote, run in parallel (N requests for N quotes), <c>to</c> = today
/// so each URL is stable for the day (CDN cache). No provider implements <see cref="IMultiSeriesProvider"/>
/// yet; when one does, its single grouped request (quotes sorted) is used instead.</item>
/// <item>Offline or failure: cached data only, with <see cref="RateSeries.IsStale"/> = true.</item>
/// <item>Concurrent identical requests share one operation; the files not read for 90 days are purged
/// on first use.</item>
/// <item>The calling thread (UI) is never blocked: each operation, including cache reads and the purge,
/// runs on the thread pool.</item>
/// <item>Never throws, cancellation included (null / empty result).</item>
/// </list>
/// "Today" is the UTC date. The last point is usually yesterday (series stop the day before): the caller
/// may append the current rate.
/// </summary>
public sealed class HistoryService : IHistoryService
{
    /// <summary>Days requested for the sparklines: 7 days plus one for the carried-over start value.</summary>
    internal const int SparklineRequestDays = 8;

    private readonly IRateProvider _provider;
    private readonly HistoryStore _store;
    private readonly TimeProvider _time;
    private readonly HistoryServiceOptions _options;
    private readonly InFlightRequests<RateSeries?> _seriesRequests = new();
    private readonly InFlightRequests<IReadOnlyDictionary<string, RateSeries>> _sparklineRequests = new();
    private int _purged;

    public HistoryService(IRateProvider provider)
        : this(provider, new HistoryStore(), TimeProvider.System)
    {
    }

    /// <summary>Explicit store, clock and options (unit tests).</summary>
    internal HistoryService(IRateProvider provider, HistoryStore store, TimeProvider time, HistoryServiceOptions? options = null)
    {
        ArgumentNullException.ThrowIfNull(provider);
        ArgumentNullException.ThrowIfNull(store);
        ArgumentNullException.ThrowIfNull(time);
        _provider = provider;
        _store = store;
        _time = time;
        _options = options ?? new HistoryServiceOptions();
    }

    public async Task<RateSeries?> GetSeriesAsync(CurrencyCode @base, CurrencyCode quote, HistoryRange range, CancellationToken ct)
    {
        if (@base.IsEmpty || quote.IsEmpty || @base == quote || !Enum.IsDefined(range)) return null;

        try
        {
            string key = $"{@base.Value}|{quote.Value}|{range}";
            var shared = _seriesRequests.GetOrStart(key, () => LoadSeriesAsync(@base, quote, range));
            return await shared.WaitAsync(ct).ConfigureAwait(false);
        }
        catch (Exception ex)
        {
            if (ex is not OperationCanceledException)
                System.Diagnostics.Debug.WriteLine($"HistoryService: series {@base}-{quote} {range} failed: {ex.Message}");
            return null;
        }
    }

    public async Task<IReadOnlyDictionary<string, RateSeries>> GetSparklinesAsync(CurrencyCode @base, IReadOnlyCollection<CurrencyCode> quotes, CancellationToken ct)
    {
        var empty = new Dictionary<string, RateSeries>();
        if (@base.IsEmpty || quotes is null) return empty;

        var sorted = quotes
            .Where(q => !q.IsEmpty && q != @base)
            .Distinct()
            .OrderBy(q => q.Value, StringComparer.Ordinal)
            .ToList();
        if (sorted.Count == 0) return empty;

        try
        {
            string key = $"{@base.Value}|{string.Join(',', sorted.Select(q => q.Value))}";
            var shared = _sparklineRequests.GetOrStart(key, () => LoadSparklinesAsync(@base, sorted));
            return await shared.WaitAsync(ct).ConfigureAwait(false);
        }
        catch (Exception ex)
        {
            if (ex is not OperationCanceledException)
                System.Diagnostics.Debug.WriteLine($"HistoryService: sparklines {@base} failed: {ex.Message}");
            return empty;
        }
    }

    private async Task<RateSeries?> LoadSeriesAsync(CurrencyCode @base, CurrencyCode quote, HistoryRange range)
    {
        await PurgeOnceAsync().ConfigureAwait(false);

        var now = _time.GetUtcNow();
        var today = Today(now);
        var grouping = range.Grouping();
        var from = range.From(today);

        var file = _store.Load(@base, quote);
        var section = SectionOf(file, grouping);
        bool stale = false;

        var plan = HistoryFetchPlanner.Plan(section, from, today, now, _options.RefreshInterval, grouping);
        if (plan is { } fetch)
        {
            var fetched = await FetchPairAsync(@base, quote, fetch, grouping).ConfigureAwait(false);
            if (fetched is null)
            {
                stale = true;
            }
            else
            {
                file = await SaveMergedAsync(@base, quote, grouping, fetch, fetched, today, now).ConfigureAwait(false);
                section = SectionOf(file, grouping);
            }
        }
        else if (file is not null)
        {
            await StampAccessAsync(@base, quote, file, now).ConfigureAwait(false);
        }

        if (section is null) return null;

        IReadOnlyList<RatePoint> points = HistorySlicer.Slice(section.Points, from);
        if (points.Count == 0) return null;
        if (points.Count > _options.MaxChartPoints)
            points = SeriesSampler.Downsample(points, _options.MaxChartPoints);

        return new RateSeries(@base, quote, points, stale);
    }

    private async Task<IReadOnlyDictionary<string, RateSeries>> LoadSparklinesAsync(CurrencyCode @base, List<CurrencyCode> quotes)
    {
        await PurgeOnceAsync().ConfigureAwait(false);

        var now = _time.GetUtcNow();
        var today = Today(now);
        var displayFrom = HistoryRange.Week.From(today);
        var range = new FetchRange(today.AddDays(-SparklineRequestDays), today);

        var files = quotes.ToDictionary(q => q, q => _store.Load(@base, q));
        bool needed = quotes.Any(q => !HistoryFetchPlanner.Covers(
            files[q]?.Daily, range.From, today, now, _options.RefreshInterval));

        var failed = new HashSet<CurrencyCode>();
        if (needed)
        {
            var fetched = await FetchManyAsync(@base, quotes, range).ConfigureAwait(false);
            foreach (var quote in quotes)
            {
                if (!fetched.TryGetValue(quote, out var points))
                {
                    failed.Add(quote);
                    continue;
                }
                files[quote] = await SaveMergedAsync(@base, quote, SeriesGrouping.Day, range, points, today, now).ConfigureAwait(false);
            }
        }
        else
        {
            foreach (var quote in quotes)
                if (files[quote] is { } file) await StampAccessAsync(@base, quote, file, now).ConfigureAwait(false);
        }

        var result = new Dictionary<string, RateSeries>(StringComparer.Ordinal);
        foreach (var quote in quotes)
        {
            if (files[quote]?.Daily is not { } section) continue;
            var points = HistorySlicer.Slice(section.Points, displayFrom);
            if (points.Count == 0) continue;
            result[quote.Value] = new RateSeries(@base, quote, points, failed.Contains(quote));
        }
        return result;
    }

    /// <summary>Downloaded points of one pair, or null on failure ([] = no data, which is a success).</summary>
    private async Task<IReadOnlyList<RatePoint>?> FetchPairAsync(CurrencyCode @base, CurrencyCode quote, FetchRange range, SeriesGrouping grouping)
    {
        try
        {
            var series = await _provider.GetSeriesAsync(@base, quote, range.From, range.To, grouping, CancellationToken.None).ConfigureAwait(false);
            if (series is null) return null;
            return series.Points ?? [];
        }
        catch (Exception ex)
        {
            System.Diagnostics.Debug.WriteLine($"HistoryService: provider failed for {@base}-{quote}: {ex.Message}");
            return null;
        }
    }

    /// <summary>
    /// Downloaded daily points per quote: one request per quote, in parallel (the current behavior: no provider
    /// implements <see cref="IMultiSeriesProvider"/> yet), or one grouped request when the provider supports it.
    /// Quotes absent from the result failed; present with no points = no data.
    /// </summary>
    private async Task<Dictionary<CurrencyCode, IReadOnlyList<RatePoint>>> FetchManyAsync(CurrencyCode @base, List<CurrencyCode> quotes, FetchRange range)
    {
        var result = new Dictionary<CurrencyCode, IReadOnlyList<RatePoint>>();

        if (_provider is IMultiSeriesProvider multi)
        {
            IReadOnlyDictionary<string, RateSeries>? grouped;
            try
            {
                grouped = await multi.GetMultiSeriesAsync(@base, quotes, range.From, range.To, SeriesGrouping.Day, CancellationToken.None).ConfigureAwait(false);
            }
            catch (Exception ex)
            {
                System.Diagnostics.Debug.WriteLine($"HistoryService: grouped request failed for {@base}: {ex.Message}");
                grouped = null;
            }
            if (grouped is null) return result;

            foreach (var quote in quotes)
                result[quote] = grouped.TryGetValue(quote.Value, out var series) && series?.Points is { } points ? points : [];
            return result;
        }

        var tasks = quotes.Select(q => FetchPairAsync(@base, q, range, SeriesGrouping.Day)).ToArray();
        var all = await Task.WhenAll(tasks).ConfigureAwait(false);
        for (int i = 0; i < quotes.Count; i++)
            if (all[i] is { } points) result[quotes[i]] = points;
        return result;
    }

    private Task<HistoryFile?> SaveMergedAsync(
        CurrencyCode @base,
        CurrencyCode quote,
        SeriesGrouping grouping,
        FetchRange range,
        IReadOnlyList<RatePoint> fetched,
        DateOnly today,
        DateTimeOffset now) =>
        _store.UpdateAsync(@base, quote, current =>
        {
            var file = current ?? new HistoryFile();
            file.LastAccessUtc = now;
            if (grouping == SeriesGrouping.Month)
            {
                file.Monthly = HistoryMerger.Merge(file.Monthly, range, fetched, today, now);
            }
            else
            {
                var daily = HistoryMerger.Merge(file.Daily, range, fetched, today, now);
                HistoryMerger.Trim(daily, HistoryRange.Year.From(today).AddDays(-_options.DailyRetentionMarginDays));
                file.Daily = daily;
            }
            return file;
        });

    /// <summary>Rewrites the last-access stamp (used by the purge) at most once per AccessStampInterval.</summary>
    private async Task StampAccessAsync(CurrencyCode @base, CurrencyCode quote, HistoryFile file, DateTimeOffset now)
    {
        if (now - file.LastAccessUtc < _options.AccessStampInterval) return;
        file.LastAccessUtc = now;
        await _store.UpdateAsync(@base, quote, current =>
        {
            if (current is null) return null;
            current.LastAccessUtc = now;
            return current;
        }).ConfigureAwait(false);
    }

    private async Task PurgeOnceAsync()
    {
        if (Interlocked.Exchange(ref _purged, 1) != 0) return;
        await _store.PurgeAsync(_time.GetUtcNow(), _options.RetentionPeriod).ConfigureAwait(false);
    }

    private static HistorySection? SectionOf(HistoryFile? file, SeriesGrouping grouping) =>
        grouping == SeriesGrouping.Month ? file?.Monthly : file?.Daily;

    private static DateOnly Today(DateTimeOffset nowUtc) => DateOnly.FromDateTime(nowUtc.UtcDateTime);
}
