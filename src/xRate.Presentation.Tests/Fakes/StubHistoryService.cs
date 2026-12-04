using xRate.Core.Currencies;
using xRate.Core.History;

namespace xRate.Presentation.Tests.Fakes;

/// <summary>Historique en mémoire : séries par (base, cotée, plage), appels enregistrés, réponse retenable.</summary>
internal sealed class StubHistoryService : IHistoryService
{
    private readonly Dictionary<(string, string, HistoryRange), RateSeries> _series = [];

    /// <summary>Appels reçus, au format "EUR/USD/Month".</summary>
    public List<string> Calls { get; } = [];

    /// <summary>Si non null, chaque appel attend cette tâche avant de répondre.</summary>
    public TaskCompletionSource? Gate { get; set; }

    /// <summary>Si non null, chaque appel lève cette exception (après <see cref="Gate"/>).</summary>
    public Exception? Failure { get; set; }

    public void Add(string @base, string quote, HistoryRange range, params double[] rates) =>
        Put(@base, quote, range, isStale: false, rates);

    public void AddStale(string @base, string quote, HistoryRange range, params double[] rates) =>
        Put(@base, quote, range, isStale: true, rates);

    private void Put(string @base, string quote, HistoryRange range, bool isStale, double[] rates)
    {
        var start = new DateOnly(2026, 11, 1);
        var points = rates.Select((r, i) => new RatePoint(start.AddDays(i), r)).ToArray();
        _series[(@base, quote, range)] = new RateSeries(CurrencyCode.Parse(@base), CurrencyCode.Parse(quote), points, isStale);
    }

    public async Task<RateSeries?> GetSeriesAsync(CurrencyCode @base, CurrencyCode quote, HistoryRange range, CancellationToken ct)
    {
        Calls.Add($"{@base}/{quote}/{range}");
        if (Gate is { } gate) await gate.Task.WaitAsync(ct);
        if (Failure is { } failure) throw failure;
        return _series.TryGetValue((@base.Value, quote.Value, range), out var s) ? s : null;
    }

    public Task<IReadOnlyDictionary<string, RateSeries>> GetSparklinesAsync(
        CurrencyCode @base, IReadOnlyCollection<CurrencyCode> quotes, CancellationToken ct) =>
        Task.FromResult<IReadOnlyDictionary<string, RateSeries>>(new Dictionary<string, RateSeries>());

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
