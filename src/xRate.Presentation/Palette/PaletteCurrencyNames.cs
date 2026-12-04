using xRate.Core.Currencies;
using xRate.Core.Helpers;

namespace xRate.Presentation.Palette;

/// <summary>Display name of a currency: catalog first, built-in v1 list (<see cref="CurrencyMapper"/>) otherwise.</summary>
internal static class PaletteCurrencyNames
{
    /// <summary>Name of <paramref name="code"/>, or null when unknown.</summary>
    public static string? NameOf(CurrencyCode code, ICurrencyCatalog? catalog)
    {
        if (code.IsEmpty) return null;
        if (catalog is not null && catalog.TryGet(code.Value, out CurrencyInfo info) && !string.IsNullOrWhiteSpace(info.Name))
        {
            return info.Name;
        }

        foreach (CurrencyItem item in CurrencyMapper.SupportedCurrencies)
        {
            if (string.Equals(item.IsoCode, code.Value, StringComparison.OrdinalIgnoreCase)) return item.Name;
        }
        return null;
    }

    /// <summary>"US Dollar · <paramref name="text"/>", or <paramref name="text"/> alone when the name is unknown.</summary>
    public static string Prefix(string? name, string text)
    {
        if (string.IsNullOrEmpty(name)) return text;
        return string.IsNullOrEmpty(text) ? name : $"{name} · {text}";
    }
}
