using xRate.Core.Currencies;
using xRate.Core.History;

namespace xRate.Presentation.Tests.Fakes;

/// <summary>In-memory history: series by (base, quote, range), recorded calls, holdable response.</summary>
internal sealed class StubHistoryService : IHistoryService
{
    private readonly Dictionary<(string, string, HistoryRange), RateSeries> _series = [];

    /// <summary>Calls received, in the format "EUR/USD/Month".</summary>
    public List<string> Calls { get; } = [];

    /// <summary>If not null, each call waits for this task before responding.</summary>
    public TaskCompletionSource? Gate { get; set; }

    /// <summary>If not null, each call throws this exception (after <see cref="Gate"/>).</summary>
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
