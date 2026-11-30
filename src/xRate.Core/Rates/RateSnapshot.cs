using xRate.Core.Currencies;

namespace xRate.Core.Rates;

/// <summary>Latest rates for one base currency.</summary>
/// <param name="Base">Base currency.</param>
/// <param name="Rates">Rate per quote code (uppercase): 1 <paramref name="Base"/> = rate × quote.</param>
/// <param name="RatesDate">Publication date of the rates (most recent), or null when unknown.</param>
/// <param name="FetchedAtUtc">When the rates were fetched, in UTC.</param>
/// <param name="Source">Name of the provider ("Frankfurter", ...).</param>
public sealed record RateSnapshot(
    CurrencyCode Base,
    IReadOnlyDictionary<string, double> Rates,
    DateOnly? RatesDate,
    DateTime FetchedAtUtc,
    string Source);
