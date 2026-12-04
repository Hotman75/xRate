namespace xRate.Core.Currencies;

/// <summary>Names left in English (catalog name): tests, and fallback when ICU is unavailable.</summary>
public sealed class NeutralCurrencyNameLocalizer : ICurrencyNameLocalizer
{
    /// <summary>Shared instance (stateless).</summary>
    public static NeutralCurrencyNameLocalizer Instance { get; } = new();

    /// <inheritdoc />
    public string GetName(CurrencyInfo currency, string? languageTag)
    {
        ArgumentNullException.ThrowIfNull(currency);
        return currency.Name;
    }
}
