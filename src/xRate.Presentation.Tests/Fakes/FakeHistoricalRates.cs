using xRate.Core.Currencies;
using xRate.Core.History;

namespace xRate.Presentation.Tests.Fakes;

/// <summary>
/// Taux datés scriptés. <see cref="Rates"/> : clé « EUR|USD|2024-03-01 » → taux (effectif = date demandée, sauf
/// <see cref="Effective"/>). <see cref="Hold"/> : les chargements attendent <see cref="ReleaseAll"/> (chargement en cours).
/// </summary>
internal sealed class FakeHistoricalRates : IHistoricalRates
{
    private readonly List<TaskCompletionSource> _held = [];

    public Dictionary<string, double> Rates { get; } = new(StringComparer.Ordinal);

    public Dictionary<string, double> Cached { get; } = new(StringComparer.Ordinal);

    /// <summary>Date effective rendue pour toutes les paires (taux d'un jour antérieur) ; null = date demandée.</summary>
    public DateOnly? Effective { get; set; }

    /// <summary>True : chaque chargement attend <see cref="ReleaseAll"/>.</summary>
    public bool Hold { get; set; }

    public List<string> Requests { get; } = [];

    /// <summary>Paires (clé <see cref="Key"/>) dont le chargement échoue (réseau, fichier) avec cette exception.</summary>
    public Dictionary<string, Exception> Failures { get; } = new(StringComparer.Ordinal);

    public static string Key(string @base, string quote, DateOnly date) => $"{@base}|{quote}|{date:yyyy-MM-dd}";

    /// <summary>
    /// Termine les chargements retenus, un par un, sur un thread sans contexte de synchronisation : chaque fin
    /// s'exécute tout de suite et dans l'ordre (sur le thread du test, les continuations partiraient dans le pool).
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
