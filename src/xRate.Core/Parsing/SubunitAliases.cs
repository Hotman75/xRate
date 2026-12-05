using xRate.Core.Currencies;
using xRate.Core.Services;

namespace xRate.Core.Parsing;

/// <summary>
/// Sub-units typed as a unit: "sat", "sats", "satoshi", "satoshis" = 10^-8 BTC ("100k sats to eur").
/// Recognized only while BTC is a known code (<see cref="CurrencyService.IsValidCurrencyCode"/>).
/// </summary>
internal static class SubunitAliases
{
    private static readonly (string Word, string Code, int Exponent)[] Table =
    {
        ("sat", "BTC", 8), ("sats", "BTC", 8), ("satoshi", "BTC", 8), ("satoshis", "BTC", 8),
    };

    /// <summary>
    /// Parent currency of <paramref name="word"/> and the power of ten dividing an amount of it
    /// ("sats" → BTC, 8); false for any other word or when the parent currency is unknown.
    /// </summary>
    public static bool TryGet(string? word, out CurrencyCode currency, out int exponent)
    {
        currency = default;
        exponent = 0;
        if (string.IsNullOrWhiteSpace(word)) return false;

        string key = CurrencyAliases.NormalizeWord(word.Trim());
        foreach (var (entry, code, power) in Table)
        {
            if (!entry.Equals(key, StringComparison.Ordinal)) continue;
            if (!CurrencyService.IsValidCurrencyCode(code)) return false;
            currency = CurrencyCode.Parse(code);
            exponent = power;
            return true;
        }
        return false;
    }
}
