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
/// <item>Invalid range (from ≥ to, from before <see cref="QueryDateParser.MinDate"/>, to after today), invalid or
/// identical codes, no data or source unavailable: null. Never throws, except <see cref="OperationCanceledException"/>
/// when <c>ct</c> is cancelled.</item>
/// </list>
/// </summary>
public sealed class HistoryRangeService : IHistoryRangeService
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
        if (from >= to || from < QueryDateParser.MinDate || to > Today()) return null;

        RateSeries? full;
        string key = $"{@base.Value}|{quote.Value}|{from.DayNumber}|{to.DayNumber}";
        if (!_cache.TryGet(key, out var cached))
        {
            try
            {
                full = await _requests.GetOrStart(key, () => FetchAsync(@base, quote, from, to, key)).WaitAsync(ct).ConfigureAwait(false);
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

        if (full is null) return null;
        if (detail == HistoryDetail.Full || full.Points.Count <= MaxChartPoints) return full;
        return full with { Points = SeriesSampler.Downsample(full.Points, MaxChartPoints) };
    }

    private async Task<RateSeries?> FetchAsync(CurrencyCode @base, CurrencyCode quote, DateOnly from, DateOnly to, string key)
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
        if (series?.Points is null) return null;

        var points = Slice(SeriesSanitizer.CleanPoints(series.Points), from, to);
        if (points.Count == 0) return null;

        var result = new RateSeries(@base, quote, points, IsStale: false);
        _cache.Set(key, result);
        return result;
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

    private DateOnly Today() => DateOnly.FromDateTime(_time.GetLocalNow().DateTime);
}
