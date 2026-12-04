using xRate.Core.Currencies;

namespace xRate.Core.History;

/// <summary>
/// Neutral <see cref="IHistoricalRates"/>: no past rate is ever known (null), no network call.
/// Placeholder, replaced by <c>HistoricalRateService</c>.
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
