using xRate.Core.Currencies;
using xRate.Core.History;
using xRate.Core.Rates;

namespace xRate.Core.Tests.History;

/// <summary>A series request received by a fake provider.</summary>
internal sealed record SeriesCall(string Base, IReadOnlyList<string> Quotes, DateOnly From, DateOnly To, SeriesGrouping Grouping);

/// <summary>
/// Single-pair provider serving in-memory data like Frankfurter: points within [from, to], preceded by the
/// last earlier point when none falls on <c>from</c> (daily), or starting at the bucket of <c>from</c> (monthly).
/// No network.
/// </summary>
internal class FakeSeriesProvider : IRateProvider
{
    private readonly Dictionary<(SeriesGrouping, string), List<RatePoint>> _data = [];
    private readonly List<SeriesCall> _calls = [];

    public string Name => "Fake";

    /// <summary>Every request fails (null), like an offline machine.</summary>
    public bool Offline { get; set; }

    /// <summary>Single-pair requests fail (null); grouped requests still answer.</summary>
    public bool PairsOffline { get; set; }

    /// <summary>Every request throws.</summary>
    public bool Throws { get; set; }

    /// <summary>Requests wait for this task before answering (concurrency tests).</summary>
    public Task? Gate { get; set; }

    public IReadOnlyList<SeriesCall> Calls
    {
        get { lock (_calls) return [.. _calls]; }
    }

    public void SetData(string quote, SeriesGrouping grouping, IEnumerable<RatePoint> points) =>
        _data[(grouping, quote)] = [.. points.OrderBy(p => p.Date)];

    public void ClearCalls()
    {
        lock (_calls) _calls.Clear();
    }

    public Task<RateSnapshot?> GetLatestAsync(CurrencyCode @base, IReadOnlyCollection<CurrencyCode>? quotes, CancellationToken ct) =>
        Task.FromResult<RateSnapshot?>(null);

    public Task<IReadOnlyList<CurrencyInfo>?> GetCurrenciesAsync(CancellationToken ct) =>
        Task.FromResult<IReadOnlyList<CurrencyInfo>?>(null);

    public async Task<RateSeries?> GetSeriesAsync(CurrencyCode @base, CurrencyCode quote, DateOnly from, DateOnly to, SeriesGrouping grouping, CancellationToken ct)
    {
        await BeforeAnswerAsync(new SeriesCall(@base, [quote.Value], from, to, grouping));
        if (Offline || PairsOffline) return null;
        return new RateSeries(@base, quote, Serve(quote, from, to, grouping), false);
    }

    protected async Task BeforeAnswerAsync(SeriesCall call)
    {
        lock (_calls) _calls.Add(call);
        if (Gate != null) await Gate;
        else await Task.Yield();
        if (Throws) throw new HttpRequestException("boom");
    }

    protected List<RatePoint> Serve(string quote, DateOnly from, DateOnly to, SeriesGrouping grouping)
    {
        if (!_data.TryGetValue((grouping, quote), out var all) || from > to) return [];

        if (grouping == SeriesGrouping.Month)
        {
            var bucket = new DateOnly(from.Year, from.Month, 1);
            return all.Where(p => p.Date >= bucket && p.Date <= to).ToList();
        }

        var result = all.Where(p => p.Date >= from && p.Date <= to).ToList();
        if (result.Count == 0 || result[0].Date > from)
        {
            var carry = all.LastOrDefault(p => p.Date < from);
            if (carry != default) result.Insert(0, carry);
        }
        return result;
    }
}

/// <summary>Same provider with grouped requests (<see cref="IMultiSeriesProvider"/>).</summary>
internal sealed class FakeMultiSeriesProvider : FakeSeriesProvider, IMultiSeriesProvider
{
    /// <summary>Quotes left out of a successful grouped answer although the single-pair request has data.</summary>
    public HashSet<string> OmitFromGrouped { get; } = new(StringComparer.OrdinalIgnoreCase);

    public async Task<IReadOnlyDictionary<string, RateSeries>?> GetMultiSeriesAsync(
        CurrencyCode @base, IReadOnlyCollection<CurrencyCode> quotes, DateOnly from, DateOnly to, SeriesGrouping grouping, CancellationToken ct)
    {
        await BeforeAnswerAsync(new SeriesCall(@base, [.. quotes.Select(q => q.Value)], from, to, grouping));
        if (Offline) return null;

        var result = new Dictionary<string, RateSeries>();
        foreach (var quote in quotes)
        {
            if (OmitFromGrouped.Contains(quote.Value)) continue;
            var points = Serve(quote, from, to, grouping);
            if (points.Count > 0) result[quote.Value] = new RateSeries(@base, quote, points, false);
        }
        return result;
    }
}
