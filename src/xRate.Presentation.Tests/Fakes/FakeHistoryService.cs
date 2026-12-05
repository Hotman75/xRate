using xRate.Core.Currencies;
using xRate.Core.History;
using xRate.Core.Settings;

namespace xRate.Presentation.Tests.Fakes;

/// <summary>In-memory history: 7-day curves provided by the test, no chart series.</summary>
internal sealed class FakeHistoryService : IHistoryService
{
    /// <summary>Curves returned by code (all bases mixed; BoardBuilder filters the base).</summary>
    public Dictionary<string, RateSeries> Sparklines { get; } = new(StringComparer.OrdinalIgnoreCase);

    public int SparklineRequests { get; private set; }

    /// <summary>Curves of a trend period other than one week (falls back to <see cref="Sparklines"/> when absent).</summary>
    public Dictionary<TrendPeriod, Dictionary<string, RateSeries>> PeriodSparklines { get; } = [];

    /// <summary>Period of each curve request, in order.</summary>
    public List<TrendPeriod> SparklinePeriods { get; } = [];

    public Task<IReadOnlyDictionary<string, RateSeries>> GetSparklinesAsync(
        CurrencyCode @base, IReadOnlyCollection<CurrencyCode> quotes, TrendPeriod period, CancellationToken ct)
    {
        SparklinePeriods.Add(period);
        if (!PeriodSparklines.TryGetValue(period, out var source)) return GetSparklinesAsync(@base, quotes, ct);

        SparklineRequests++;
        var result = new Dictionary<string, RateSeries>(StringComparer.OrdinalIgnoreCase);
        foreach (var quote in quotes)
        {
            if (source.TryGetValue(quote.Value, out var series)) result[quote.Value] = series;
        }
        return Task.FromResult<IReadOnlyDictionary<string, RateSeries>>(result);
    }

    public Task<RateSeries?> GetSeriesAsync(CurrencyCode @base, CurrencyCode quote, HistoryRange range, CancellationToken ct) =>
        Task.FromResult<RateSeries?>(null);

    public Task<IReadOnlyDictionary<string, RateSeries>> GetSparklinesAsync(
        CurrencyCode @base, IReadOnlyCollection<CurrencyCode> quotes, CancellationToken ct)
    {
        SparklineRequests++;
        var result = new Dictionary<string, RateSeries>(StringComparer.OrdinalIgnoreCase);
        foreach (var quote in quotes)
        {
            if (Sparklines.TryGetValue(quote.Value, out var series)) result[quote.Value] = series;
        }
        return Task.FromResult<IReadOnlyDictionary<string, RateSeries>>(result);
    }

    /// <summary>One <see cref="GetSeriesAsync"/> per distinct quote; quotes without series are absent.</summary>
    public async Task<IReadOnlyDictionary<string, RateSeries>> GetSeriesManyAsync(
        CurrencyCode @base, IReadOnlyCollection<CurrencyCode> quotes, HistoryRange range, CancellationToken ct)
    {
        var result = new Dictionary<string, RateSeries>(StringComparer.OrdinalIgnoreCase);
        foreach (var quote in quotes.Distinct())
        {
            if (await GetSeriesAsync(@base, quote, range, ct) is { } series) result[quote.Value] = series;
        }
        return result;
    }
}
