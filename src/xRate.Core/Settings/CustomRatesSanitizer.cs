using xRate.Core.Currencies;

namespace xRate.Core.Settings;

/// <summary>
/// Repairs <see cref="AppPreferences.CustomRates"/> (phase 7b): null list or entries, codes that are not 3 to 5 letters
/// (uppercased otherwise; the catalog is not consulted, like the removal of a favorite), same base and quote,
/// rate not finite or ≤ 0, second entry of a pair (in either direction: the inverse uses 1 / rate), beyond
/// <see cref="AppPreferences.MaxCustomRates"/>. The first valid entry of a pair wins.
/// </summary>
internal static class CustomRatesSanitizer
{
    public static List<CustomRatePreference> Sanitize(List<CustomRatePreference>? rates)
    {
        var result = new List<CustomRatePreference>();
        if (rates is null) return result;

        var seen = new HashSet<(string, string)>();
        foreach (var rate in rates)
        {
            if (result.Count >= AppPreferences.MaxCustomRates) break;
            if (rate is null || !double.IsFinite(rate.Rate) || rate.Rate <= 0) continue;
            if (!CurrencyCode.TryParse(rate.Base, out var @base) || !CurrencyCode.TryParse(rate.Quote, out var quote)) continue;
            if (@base == quote) continue;

            var key = string.CompareOrdinal(@base.Value, quote.Value) < 0 ? (@base.Value, quote.Value) : (quote.Value, @base.Value);
            if (!seen.Add(key)) continue;

            rate.Base = @base.Value;
            rate.Quote = quote.Value;
            result.Add(rate);
        }
        return result;
    }
}
