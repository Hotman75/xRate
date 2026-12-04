using xRate.Core.Currencies;
using xRate.Core.History;

namespace xRate.Presentation.Tests.Fakes;

/// <summary>Historique en mémoire : courbes 7 j fournies par le test, aucune série de graphe.</summary>
internal sealed class FakeHistoryService : IHistoryService
{
    /// <summary>Courbes renvoyées par code (toutes bases confondues ; BoardBuilder filtre la base).</summary>
    public Dictionary<string, RateSeries> Sparklines { get; } = new(StringComparer.OrdinalIgnoreCase);

    public int SparklineRequests { get; private set; }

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
