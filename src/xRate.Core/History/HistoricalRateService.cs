using xRate.Core.Charting;
using xRate.Core.Currencies;
using xRate.Core.Parsing;
using xRate.Core.Rates;

namespace xRate.Core.History;

/// <summary>
/// Rates at a past date (phase 7b §2.2) through <see cref="IRateProvider.GetSeriesAsync"/>: daily series over the
/// <see cref="WindowDays"/> days before the date, last valid point on or before it (Friday for a Sunday).
/// <list type="bullet">
/// <item><b>Never the current rate as a fallback</b>: no point in the window = null.</item>
/// <item>In-memory LRU cache of <see cref="CacheCapacity"/> entries (rates found, and "no rate" for dates at least
/// two days old); never written to disk. A failed source (null series, exception) is not cached.</item>
/// <item>Concurrent identical requests share one call, run on the thread pool; cancelling one caller does not cancel
/// the shared call.</item>
/// <item>Before <see cref="QueryDateParser.MinDate"/>, after today (local date of the clock) or invalid codes: null,
/// without network call. Same currency: rate 1.</item>
/// <item>Never throws, except <see cref="OperationCanceledException"/> when <c>ct</c> is cancelled
/// (contract of <see cref="IHistoricalRates"/>).</item>
/// </list>
/// </summary>
public sealed class HistoricalRateService : IHistoricalRates
{
    /// <summary>Days searched before the requested date.</summary>
    public const int WindowDays = 10;

    /// <summary>Entries kept in memory.</summary>
    public const int CacheCapacity = 256;

    private readonly IRateProvider _provider;
    private readonly TimeProvider _time;
    private readonly LruCache<string, HistoricalRate?> _cache = new(CacheCapacity, StringComparer.Ordinal);
    private readonly InFlightRequests<HistoricalRate?> _requests = new();

    public HistoricalRateService(IRateProvider provider)
        : this(provider, TimeProvider.System)
    {
    }

    public HistoricalRateService(IRateProvider provider, TimeProvider time)
    {
        ArgumentNullException.ThrowIfNull(provider);
        ArgumentNullException.ThrowIfNull(time);
        _provider = provider;
        _time = time;
    }

    /// <summary>Number of cached entries (tests).</summary>
    internal int CachedCount => _cache.Count;

    public async Task<HistoricalRate?> GetRateAsync(CurrencyCode @base, CurrencyCode quote, DateOnly date, CancellationToken ct)
    {
        ct.ThrowIfCancellationRequested();
        if (!IsValidRequest(@base, quote, date)) return null;
        if (@base == quote) return new HistoricalRate(date, date, 1);

        string key = Key(@base, quote, date);
        if (_cache.TryGet(key, out var cached)) return cached;

        try
        {
            var shared = _requests.GetOrStart(key, () => FetchAsync(@base, quote, date, key));
            return await shared.WaitAsync(ct).ConfigureAwait(false);
        }
        catch (OperationCanceledException) when (ct.IsCancellationRequested)
        {
            throw;
        }
        catch (Exception ex)
        {
            System.Diagnostics.Debug.WriteLine($"HistoricalRateService: {@base}-{quote} on {date:yyyy-MM-dd} failed: {ex.Message}");
            return null;
        }
    }

    public HistoricalRate? TryGetCached(CurrencyCode @base, CurrencyCode quote, DateOnly date)
    {
        if (!IsValidRequest(@base, quote, date)) return null;
        if (@base == quote) return new HistoricalRate(date, date, 1);
        return _cache.TryGet(Key(@base, quote, date), out var cached) ? cached : null;
    }

    private async Task<HistoricalRate?> FetchAsync(CurrencyCode @base, CurrencyCode quote, DateOnly date, string key)
    {
        RateSeries? series;
        try
        {
            series = await _provider.GetSeriesAsync(@base, quote, date.AddDays(-WindowDays), date, SeriesGrouping.Day, CancellationToken.None)
                .ConfigureAwait(false);
        }
        catch (Exception ex)
        {
            System.Diagnostics.Debug.WriteLine($"HistoricalRateService: provider failed for {@base}-{quote}: {ex.Message}");
            return null;
        }
        if (series is null) return null; // source unavailable: not cached, retried next time

        var rate = LastOnOrBefore(series.Points, date);
        if (rate is not null || date <= Today().AddDays(-2)) _cache.Set(key, rate);
        return rate;
    }

    /// <summary>Last valid point dated within [date − <see cref="WindowDays"/>, date].</summary>
    internal static HistoricalRate? LastOnOrBefore(IReadOnlyList<RatePoint>? points, DateOnly date)
    {
        if (points is null) return null;
        var from = date.AddDays(-WindowDays);
        RatePoint? best = null;
        foreach (var p in points)
        {
            if (p.Date > date || p.Date < from || !SeriesSanitizer.IsValid(p.Rate)) continue;
            if (best is null || p.Date >= best.Value.Date) best = p;
        }
        return best is { } b ? new HistoricalRate(date, b.Date, b.Rate) : null;
    }

    private bool IsValidRequest(CurrencyCode @base, CurrencyCode quote, DateOnly date) =>
        !@base.IsEmpty && !quote.IsEmpty && date >= QueryDateParser.MinDate && date <= Today();

    private DateOnly Today() => DateOnly.FromDateTime(_time.GetLocalNow().DateTime);

    private static string Key(CurrencyCode @base, CurrencyCode quote, DateOnly date) =>
        $"{@base.Value}|{quote.Value}|{date.DayNumber}";
}
