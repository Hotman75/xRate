using xRate.Core.Currencies;
using xRate.Core.History;
using xRate.Core.Rates;

namespace xRate.Core.Tests.Rates;

/// <summary>Fournisseur de taux scripté pour CurrencyService : renvoie <see cref="Latest"/> et note les appels.</summary>
internal sealed class FakeRateProvider(string name = RateSourceNames.Frankfurter) : IRateProvider
{
    private readonly List<(CurrencyCode Base, IReadOnlyCollection<CurrencyCode>? Quotes)> _calls = [];

    public string Name => name;

    /// <summary>Réponse de <see cref="GetLatestAsync"/> (null = échec).</summary>
    public Func<CurrencyCode, IReadOnlyCollection<CurrencyCode>?, RateSnapshot?> Latest { get; set; } = (_, _) => null;

    public IReadOnlyList<(CurrencyCode Base, IReadOnlyCollection<CurrencyCode>? Quotes)> Calls
    {
        get { lock (_calls) return [.. _calls]; }
    }

    /// <summary>Vrai : <see cref="GetLatestAsync"/> ne répond jamais et attend l'annulation du jeton (source bloquée).</summary>
    public bool HangUntilCancelled { get; set; }

    public async Task<RateSnapshot?> GetLatestAsync(CurrencyCode @base, IReadOnlyCollection<CurrencyCode>? quotes, CancellationToken ct)
    {
        lock (_calls) _calls.Add((@base, quotes));
        if (HangUntilCancelled) await Task.Delay(Timeout.Infinite, ct);
        return Latest(@base, quotes);
    }

    public Task<RateSeries?> GetSeriesAsync(CurrencyCode @base, CurrencyCode quote, DateOnly from, DateOnly to, SeriesGrouping grouping, CancellationToken ct) =>
        Task.FromResult<RateSeries?>(null);

    public Task<IReadOnlyList<CurrencyInfo>?> GetCurrenciesAsync(CancellationToken ct) =>
        Task.FromResult<IReadOnlyList<CurrencyInfo>?>(null);

    public static RateSnapshot Snapshot(string @base, string source, DateOnly? date, params (string Code, double Rate)[] rates) =>
        new(CurrencyCode.Parse(@base), rates.ToDictionary(r => r.Code, r => r.Rate, StringComparer.OrdinalIgnoreCase),
            date, DateTime.UtcNow, source);
}
