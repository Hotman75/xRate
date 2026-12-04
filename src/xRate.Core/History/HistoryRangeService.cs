using xRate.Core.Charting;
using xRate.Core.Currencies;
using xRate.Core.Parsing;
using xRate.Core.Rates;

namespace xRate.Core.History;

/// <summary>
/// Series over a free range (phase 7b §2.6, "Custom") through <see cref="IRateProvider.GetSeriesAsync"/>.
/// <list type="bullet">
/// <item>Step from the length of the range (<see cref="GroupingFor"/>): daily up to 366 days, weekly up to 5 years,
/// monthly beyond.</item>
/// <item>Points from <c>from</c> to <c>to</c>, preceded by the last earlier point when none falls on <c>from</c>
/// (same rule as the fixed ranges: weekly / monthly bucket, weekend).</item>
/// <item><see cref="HistoryDetail.Chart"/>: downsampled to <see cref="MaxChartPoints"/> points by
/// <see cref="SeriesSampler"/>; <see cref="HistoryDetail.Full"/>: the complete series (statistics, CSV).</item>
/// <item>Complete series kept in memory (LRU of <see cref="CacheCapacity"/> ranges): the chart and the export of the
/// same range share one download; concurrent identical requests share one call. Nothing written to disk.</item>
/// <item>Several pairs over one range (<see cref="GetManyAsync"/>, HistoryRangeService.Many.cs): one grouped request
/// when the provider implements <see cref="IMultiSeriesProvider"/>, one request per pair otherwise or on failure.</item>
/// <item>Invalid range (from ≥ to, from before <see cref="QueryDateParser.MinDate"/>, to after
/// <see cref="HistoryCalendar.LatestDate"/>), invalid or identical codes, no data or source unavailable: null. Never throws, except <see cref="OperationCanceledException"/>
/// when <c>ct</c> is cancelled.</item>
/// </list>
/// </summary>
public sealed partial class HistoryRangeService : IHistoryRangeService
{
    /// <summary>Maximum number of points of a <see cref="HistoryDetail.Chart"/> series (same as the fixed ranges).</summary>
    public const int MaxChartPoints = 200;

    /// <summary>Complete series kept in memory.</summary>
    public const int CacheCapacity = 16;

    /// <summary>Longest range with a daily step, in days.</summary>
    public const int MaxDailyDays = 366;

    /// <summary>Longest range with a weekly step, in years.</summary>
    public const int MaxWeeklyYears = 5;

    private readonly IRateProvider _provider;
    private readonly TimeProvider _time;
    private readonly LruCache<string, RateSeries> _cache = new(CacheCapacity, StringComparer.Ordinal);
    private readonly InFlightRequests<RateSeries?> _requests = new();

    public HistoryRangeService(IRateProvider provider)
        : this(provider, TimeProvider.System)
    {
    }

    public HistoryRangeService(IRateProvider provider, TimeProvider time)
    {
        ArgumentNullException.ThrowIfNull(provider);
        ArgumentNullException.ThrowIfNull(time);
        _provider = provider;
        _time = time;
    }

    /// <summary>Step of the range [<paramref name="from"/>, <paramref name="to"/>].</summary>
    public static SeriesGrouping GroupingFor(DateOnly from, DateOnly to)
    {
        if (to.DayNumber - from.DayNumber <= MaxDailyDays) return SeriesGrouping.Day;
        if (to <= from.AddYears(MaxWeeklyYears)) return SeriesGrouping.Week;
        return SeriesGrouping.Month;
    }

    public async Task<RateSeries?> GetRangeAsync(CurrencyCode @base, CurrencyCode quote, DateOnly from, DateOnly to, HistoryDetail detail, CancellationToken ct)
    {
        ct.ThrowIfCancellationRequested();
        if (@base.IsEmpty || quote.IsEmpty || @base == quote || !Enum.IsDefined(detail)) return null;
        if (!IsValidRange(from, to)) return null;

        RateSeries? full;
        string key = CacheKey(@base, quote, from, to);
        if (!_cache.TryGet(key, out var cached))
        {
            try
            {
                full = await _requests.GetOrStart(key, () => FetchAsync(@base, quote, from, to)).WaitAsync(ct).ConfigureAwait(false);
            }
            catch (OperationCanceledException) when (ct.IsCancellationRequested)
            {
                throw;
            }
            catch (Exception ex)
            {
                System.Diagnostics.Debug.WriteLine($"HistoryRangeService: {@base}-{quote} failed: {ex.Message}");
                return null;
            }
        }
        else
        {
            full = cached;
        }

        return full is null ? null : ForDetail(full, detail);
    }

    /// <summary>Complete series as is (<see cref="HistoryDetail.Full"/>), or downsampled for drawing.</summary>
    private static RateSeries ForDetail(RateSeries full, HistoryDetail detail) =>
        detail == HistoryDetail.Full || full.Points.Count <= MaxChartPoints
            ? full
            : full with { Points = SeriesSampler.Downsample(full.Points, MaxChartPoints) };

    /// <summary>
    /// True for a range accepted by <see cref="GetRangeAsync"/> and <see cref="GetManyAsync"/>; the last date may be the
    /// local or the UTC date (<see cref="HistoryCalendar.LatestDate"/>).
    /// </summary>
    private bool IsValidRange(DateOnly from, DateOnly to) =>
        from < to && from >= QueryDateParser.MinDate && to <= HistoryCalendar.LatestDate(_time);

    private static string CacheKey(CurrencyCode @base, CurrencyCode quote, DateOnly from, DateOnly to) =>
        $"{@base.Value}|{quote.Value}|{from.DayNumber}|{to.DayNumber}";

    /// <summary>Downloaded points cleaned and sliced to [from, to], cached; null without points.</summary>
    private RateSeries? Complete(CurrencyCode @base, CurrencyCode quote, IReadOnlyList<RatePoint> downloaded, DateOnly from, DateOnly to)
    {
        var points = Slice(SeriesSanitizer.CleanPoints(downloaded), from, to);
        if (points.Count == 0) return null;

        var result = new RateSeries(@base, quote, points, IsStale: false);
        _cache.Set(CacheKey(@base, quote, from, to), result);
        return result;
    }

    private async Task<RateSeries?> FetchAsync(CurrencyCode @base, CurrencyCode quote, DateOnly from, DateOnly to)
    {
        RateSeries? series;
        try
        {
            series = await _provider.GetSeriesAsync(@base, quote, from, to, GroupingFor(from, to), CancellationToken.None).ConfigureAwait(false);
        }
        catch (Exception ex)
        {
            System.Diagnostics.Debug.WriteLine($"HistoryRangeService: provider failed for {@base}-{quote}: {ex.Message}");
            return null;
        }
        return series?.Points is null ? null : Complete(@base, quote, series.Points, from, to);
    }

    /// <summary>Points within [from, to], preceded by the last earlier point when none falls on <paramref name="from"/>.</summary>
    internal static List<RatePoint> Slice(List<RatePoint> sorted, DateOnly from, DateOnly to)
    {
        var result = new List<RatePoint>(sorted.Count);
        RatePoint? carry = null;
        foreach (var p in sorted)
        {
            if (p.Date > to) break;
            if (p.Date < from)
            {
                carry = p;
                continue;
            }
            if (result.Count == 0 && carry is { } c && p.Date > from) result.Add(c);
            result.Add(p);
        }
        if (result.Count == 0 && carry is { } only) result.Add(only);
        return result;
    }
}
