using xRate.Core.Currencies;
using xRate.Core.History;

namespace xRate.Core.Tests.Widgets;

/// <summary>History whose 7-day series are generated (rising line per quote) or fail on demand.</summary>
internal sealed class FakeHistoryService : IHistoryService
{
    public Exception? SparklinesError { get; set; }

    public List<IReadOnlyCollection<CurrencyCode>> SparklineCalls { get; } = [];

    public Task<RateSeries?> GetSeriesAsync(CurrencyCode @base, CurrencyCode quote, HistoryRange range, CancellationToken ct) =>
        Task.FromResult<RateSeries?>(null);

    public Task<IReadOnlyDictionary<string, RateSeries>> GetSparklinesAsync(
        CurrencyCode @base, IReadOnlyCollection<CurrencyCode> quotes, CancellationToken ct)
    {
        SparklineCalls.Add(quotes);
        if (SparklinesError is not null) return Task.FromException<IReadOnlyDictionary<string, RateSeries>>(SparklinesError);

        IReadOnlyDictionary<string, RateSeries> result = quotes.ToDictionary(
            q => q.Value,
            q => new RateSeries(@base, q,
                [.. Enumerable.Range(0, 7).Select(i => new RatePoint(new DateOnly(2026, 11, 22).AddDays(i), 1.0 + i * 0.01))],
                IsStale: false));
        return Task.FromResult(result);
    }

    /// <summary>Phase 11: one <see cref="GetSeriesAsync"/> per distinct quote; quotes without series are absent.</summary>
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
