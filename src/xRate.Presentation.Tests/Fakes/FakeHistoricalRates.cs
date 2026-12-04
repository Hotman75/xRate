using xRate.Core.Currencies;
using xRate.Core.History;

namespace xRate.Presentation.Tests.Fakes;

/// <summary>
/// Scripted dated rates. <see cref="Rates"/>: key "EUR|USD|2024-03-01" -> rate (effective = requested date, except
/// <see cref="Effective"/>). <see cref="Hold"/>: loads wait for <see cref="ReleaseAll"/> (load in progress).
/// </summary>
internal sealed class FakeHistoricalRates : IHistoricalRates
{
    private readonly List<TaskCompletionSource> _held = [];

    public Dictionary<string, double> Rates { get; } = new(StringComparer.Ordinal);

    public Dictionary<string, double> Cached { get; } = new(StringComparer.Ordinal);

    /// <summary>Effective date returned for all pairs (rate of an earlier day); null = requested date.</summary>
    public DateOnly? Effective { get; set; }

    /// <summary>True: every load waits for <see cref="ReleaseAll"/>.</summary>
    public bool Hold { get; set; }

    public List<string> Requests { get; } = [];

    /// <summary>Pairs (key <see cref="Key"/>) whose load fails (network, file) with this exception.</summary>
    public Dictionary<string, Exception> Failures { get; } = new(StringComparer.Ordinal);

    public static string Key(string @base, string quote, DateOnly date) => $"{@base}|{quote}|{date:yyyy-MM-dd}";

    /// <summary>
    /// Completes the held loads, one by one, on a thread without a synchronization context: each completion
    /// runs right away and in order (on the test thread, the continuations would go to the pool).
    /// </summary>
    public void ReleaseAll()
    {
        var held = _held.ToArray();
        _held.Clear();
        var thread = new Thread(() =>
        {
            foreach (var gate in held) gate.SetResult();
        });
        thread.Start();
        thread.Join();
    }

    public async Task<HistoricalRate?> GetRateAsync(CurrencyCode @base, CurrencyCode quote, DateOnly date, CancellationToken ct)
    {
        string key = Key(@base.Value, quote.Value, date);
        Requests.Add(key);
        if (Failures.TryGetValue(key, out var failure)) throw failure;
        if (Hold)
        {
            var gate = new TaskCompletionSource();
            _held.Add(gate);
            await gate.Task.ConfigureAwait(false);
        }
        return Rates.TryGetValue(key, out double rate) ? new HistoricalRate(date, Effective ?? date, rate) : null;
    }

    public HistoricalRate? TryGetCached(CurrencyCode @base, CurrencyCode quote, DateOnly date) =>
        Cached.TryGetValue(Key(@base.Value, quote.Value, date), out double rate) ? new HistoricalRate(date, Effective ?? date, rate) : null;
}
