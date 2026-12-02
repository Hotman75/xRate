using xRate.Core.Currencies;

namespace xRate.Core.History;

/// <summary>
/// Neutral <see cref="IHistoricalRates"/>: no past rate is ever known (null), no network call.
/// Lot 0 placeholder, replaced by <c>HistoricalRateService</c> (Lot A, T5).
/// </summary>
internal sealed class UnavailableHistoricalRates : IHistoricalRates
{
    public static UnavailableHistoricalRates Instance { get; } = new();

    private UnavailableHistoricalRates()
    {
    }

    public Task<HistoricalRate?> GetRateAsync(CurrencyCode @base, CurrencyCode quote, DateOnly date, CancellationToken ct)
    {
        ct.ThrowIfCancellationRequested();
        return Task.FromResult<HistoricalRate?>(null);
    }

    public HistoricalRate? TryGetCached(CurrencyCode @base, CurrencyCode quote, DateOnly date) => null;
}
