using xRate.Core.Currencies;
using xRate.Core.History;

namespace xRate.Core.Rates;

/// <summary>A source of exchange rates (Frankfurter, fawazahmed0 fallback...).</summary>
public interface IRateProvider
{
    /// <summary>Display name of the source.</summary>
    string Name { get; }

    /// <summary>Latest rates for <paramref name="base"/>; all quotes when <paramref name="quotes"/> is null. Null on failure.</summary>
    Task<RateSnapshot?> GetLatestAsync(CurrencyCode @base, IReadOnlyCollection<CurrencyCode>? quotes, CancellationToken ct);

    /// <summary>Time series of one pair between two dates (inclusive). Null on failure or when not supported.</summary>
    Task<RateSeries?> GetSeriesAsync(CurrencyCode @base, CurrencyCode quote, DateOnly from, DateOnly to, SeriesGrouping grouping, CancellationToken ct);

    /// <summary>Currencies supported by the source. Null on failure.</summary>
    Task<IReadOnlyList<CurrencyInfo>?> GetCurrenciesAsync(CancellationToken ct);
}
