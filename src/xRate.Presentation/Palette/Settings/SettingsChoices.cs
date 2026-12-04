using xRate.Core.Currencies;
using xRate.Core.Helpers;

namespace xRate.Presentation.Palette.Settings;

/// <summary>
/// Choices of the default-currency lists of the extension settings form (docs/v2/PHASE11-EXT.md V2). Pure, no I/O.
/// </summary>
/// <remarks>
/// <list type="bullet">
/// <item>Currencies of the catalog (<c>PaletteHost.Catalog</c>: names already localized in the display language, as in
/// the rest of the palette); built-in v1 list (<see cref="CurrencyMapper.SupportedCurrencies"/>) when the catalog is
/// absent or empty.</item>
/// <item>v1 title kept: "USD - US Dollar", with the v1 emoji of metals and crypto ("🥇 XAU - Gold"). Sorted by code
/// (v1 order).</item>
/// <item>The current values are always offered, even when the catalog does not list them, so that the form never shows
/// an empty selection (appended after the catalog, name from the v1 list when known).</item>
/// </list>
/// </remarks>
public static class SettingsChoices
{
    /// <summary>v1 emoji per code (metals and crypto only), built once.</summary>
    private static readonly Lazy<Dictionary<string, string>> Emojis = new(() =>
    {
        var map = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
        foreach (CurrencyItem item in CurrencyMapper.SupportedCurrencies)
        {
            if (item.IsEmoji) map.TryAdd(item.IsoCode, item.Emoji);
        }
        return map;
    });

    /// <summary>Choices from <paramref name="catalog"/>, with <paramref name="defaultFrom"/> and <paramref name="defaultTo"/> always present.</summary>
    public static IReadOnlyList<SettingsChoice> Build(ICurrencyCatalog? catalog, CurrencyCode defaultFrom, CurrencyCode defaultTo) =>
        Build(catalog?.All, [defaultFrom, defaultTo]);

    /// <summary>
    /// Choices from <paramref name="currencies"/> (built-in v1 list when null or empty), sorted by code, duplicates
    /// removed, then each of <paramref name="current"/> not listed yet (empty codes ignored).
    /// </summary>
    public static IReadOnlyList<SettingsChoice> Build(IReadOnlyList<CurrencyInfo>? currencies, IEnumerable<CurrencyCode> current)
    {
        ArgumentNullException.ThrowIfNull(current);

        var choices = new List<SettingsChoice>(currencies?.Count ?? CurrencyMapper.SupportedCurrencies.Count);
        var seen = new HashSet<CurrencyCode>();

        if (currencies is { Count: > 0 })
        {
            foreach (CurrencyInfo info in currencies.OrderBy(c => c.Code.Value, StringComparer.Ordinal))
            {
                if (!info.Code.IsEmpty && seen.Add(info.Code)) choices.Add(new SettingsChoice(Title(info.Code, info.Name), info.Code));
            }
        }
        else
        {
            foreach (CurrencyItem item in CurrencyMapper.SupportedCurrencies)
            {
                if (CurrencyCode.TryParse(item.IsoCode, out CurrencyCode code) && seen.Add(code))
                {
                    choices.Add(new SettingsChoice(Title(code, item.Name), code));
                }
            }
        }

        foreach (CurrencyCode code in current)
        {
            if (code.IsEmpty || !seen.Add(code)) continue;
            choices.Add(new SettingsChoice(Title(code, PaletteCurrencyNames.NameOf(code, catalog: null)), code));
        }
        return choices;
    }

    /// <summary>True when <paramref name="code"/> is one of <paramref name="choices"/>.</summary>
    public static bool Contains(IReadOnlyList<SettingsChoice> choices, CurrencyCode code)
    {
        ArgumentNullException.ThrowIfNull(choices);
        foreach (SettingsChoice choice in choices)
        {
            if (choice.Code == code) return true;
        }
        return false;
    }

    /// <summary>v1 title: "[emoji ]CODE - Name", or "[emoji ]CODE" without name.</summary>
    private static string Title(CurrencyCode code, string? name)
    {
        string title = string.IsNullOrWhiteSpace(name) ? code.Value : $"{code.Value} - {name}";
        string? emoji = EmojiOf(code);
        return string.IsNullOrEmpty(emoji) ? title : $"{emoji} {title}";
    }

    /// <summary>v1 emoji of a metal or crypto (<see cref="CurrencyItem.Emoji"/>); null for fiat or unknown codes.</summary>
    private static string? EmojiOf(CurrencyCode code) => Emojis.Value.TryGetValue(code.Value, out string? emoji) ? emoji : null;
}
