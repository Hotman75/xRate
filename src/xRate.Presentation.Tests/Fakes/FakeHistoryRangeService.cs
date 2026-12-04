using xRate.Core.Currencies;
using xRate.Core.History;

namespace xRate.Presentation.Tests.Fakes;

/// <summary>Series by date range: one full series and one chart series per pair, recorded calls.</summary>
internal sealed class FakeHistoryRangeService : IHistoryRangeService
{
    private readonly Dictionary<(string, string, HistoryDetail), double[]> _rates = [];

    /// <summary>Calls received, in the format "EUR/USD/2026-11-01/2026-11-30/Full".</summary>
    public List<string> Calls { get; } = [];

    /// <summary>If not null, the <see cref="HistoryDetail.Full"/> calls wait for this task.</summary>
    public TaskCompletionSource? FullGate { get; set; }

    /// <summary>Rates of the pair for <paramref name="detail"/>, one point per day from the requested date.</summary>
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

    /// <summary>One <see cref="GetRangeAsync"/> request per distinct currency; pairs without data are absent.</summary>
    public async Task<IReadOnlyDictionary<string, RateSeries>> GetManyAsync(
        CurrencyCode @base, IReadOnlyCollection<CurrencyCode> quotes, DateOnly from, DateOnly to, HistoryDetail detail, CancellationToken ct)
    {
        var result = new Dictionary<string, RateSeries>(StringComparer.OrdinalIgnoreCase);
        foreach (var quote in quotes.Distinct())
        {
            if (await GetRangeAsync(@base, quote, from, to, detail, ct) is { } series) result[quote.Value] = series;
        }
        return result;
    }
}
