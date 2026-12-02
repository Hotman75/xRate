using xRate.Core.Currencies;
using xRate.Core.History;

namespace xRate.Presentation.Tests.Fakes;

/// <summary>Séries par plage de dates : une série complète et une série de graphe par paire, appels enregistrés.</summary>
internal sealed class FakeHistoryRangeService : IHistoryRangeService
{
    private readonly Dictionary<(string, string, HistoryDetail), double[]> _rates = [];

    /// <summary>Appels reçus, au format "EUR/USD/2026-11-01/2026-11-30/Full".</summary>
    public List<string> Calls { get; } = [];

    /// <summary>Si non null, les appels <see cref="HistoryDetail.Full"/> attendent cette tâche.</summary>
    public TaskCompletionSource? FullGate { get; set; }

    /// <summary>Taux de la paire pour <paramref name="detail"/>, un point par jour à partir de la date demandée.</summary>
    public void Add(string @base, string quote, HistoryDetail detail, params double[] rates) =>
        _rates[(@base, quote, detail)] = rates;

    public async Task<RateSeries?> GetRangeAsync(CurrencyCode @base, CurrencyCode quote, DateOnly from, DateOnly to, HistoryDetail detail, CancellationToken ct)
    {
        Calls.Add($"{@base}/{quote}/{from:yyyy-MM-dd}/{to:yyyy-MM-dd}/{detail}");
        if (detail == HistoryDetail.Full && FullGate is { } gate) await gate.Task.WaitAsync(ct);
        if (!_rates.TryGetValue((@base.Value, quote.Value, detail), out var rates)) return null;
        var points = rates.Select((r, i) => new RatePoint(from.AddDays(i), r)).ToArray();
        return new RateSeries(@base, quote, points, false);
    }
}
