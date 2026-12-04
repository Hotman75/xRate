using xRate.Core.Currencies;
using xRate.Core.History;

namespace xRate.Core.Rates;

/// <summary>
/// <see cref="IRateProvider"/> that also tells "no data" apart from "source down",
/// so that <see cref="FailoverRateProvider"/> only falls back on a real outage.
/// </summary>
internal interface IDetailedRateProvider : IRateProvider
{
    Task<ProviderResult<RateSnapshot>> TryGetLatestAsync(CurrencyCode @base, IReadOnlyCollection<CurrencyCode>? quotes, CancellationToken ct);

    Task<ProviderResult<RateSeries>> TryGetSeriesAsync(CurrencyCode @base, CurrencyCode quote, DateOnly from, DateOnly to, SeriesGrouping grouping, CancellationToken ct);

    Task<ProviderResult<IReadOnlyList<CurrencyInfo>>> TryGetCurrenciesAsync(CancellationToken ct);
}
