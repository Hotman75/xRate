using xRate.Core.Helpers;

namespace xRate.Core.Currencies;

/// <summary>
/// Builds <see cref="CurrencyInfo"/> lists from the API entries or from the built-in list
/// (<see cref="CurrencyMapper.SupportedCurrencies"/>). Kind and name come from the API when
/// provided, otherwise from the built-in list; symbols always come from CurrencyMapper.
/// </summary>
internal static class CatalogBuilder
{
    private static readonly Dictionary<string, CurrencyItem> BuiltIn =
        CurrencyMapper.SupportedCurrencies
            .GroupBy(c => c.IsoCode, StringComparer.OrdinalIgnoreCase)
            .ToDictionary(g => g.Key, g => g.First(), StringComparer.OrdinalIgnoreCase);

    /// <summary>Built-in fallback list, sorted by code.</summary>
    public static IReadOnlyList<CurrencyInfo> FromBuiltIn()
    {
        var list = new List<CurrencyInfo>(BuiltIn.Count);
        foreach (var item in CurrencyMapper.SupportedCurrencies)
        {
            if (!CurrencyCode.TryParse(item.IsoCode, out var code)) continue;
            list.Add(new CurrencyInfo(code, item.Name, item.Kind, SymbolOrNull(item)));
        }
        return Sort(list);
    }

    /// <summary>
    /// List built from API entries, sorted by code. Entries with an invalid code are skipped,
    /// duplicates keep the first occurrence. Empty when nothing usable.
    /// </summary>
    public static IReadOnlyList<CurrencyInfo> FromApi(IEnumerable<FrankfurterCurrencyDto?>? entries)
    {
        var list = new List<CurrencyInfo>();
        if (entries is null) return list;

        var seen = new HashSet<string>(StringComparer.Ordinal);
        foreach (var entry in entries)
        {
            if (entry is null || !CurrencyCode.TryParse(entry.IsoCode, out var code)) continue;
            if (!seen.Add(code.Value)) continue;

            BuiltIn.TryGetValue(code.Value, out var builtIn);

            string name = !string.IsNullOrWhiteSpace(entry.Name) ? entry.Name.Trim()
                : !string.IsNullOrWhiteSpace(builtIn?.Name) ? builtIn.Name
                : code.Value;

            CurrencyKind kind = ParseKind(entry.Type) ?? builtIn?.Kind ?? CurrencyKind.Fiat;

            list.Add(new CurrencyInfo(code, name, kind, builtIn is null ? null : SymbolOrNull(builtIn)));
        }
        return Sort(list);
    }

    /// <summary>Frankfurter "type" → kind; null when missing or unknown.</summary>
    public static CurrencyKind? ParseKind(string? type) => type?.Trim().ToLowerInvariant() switch
    {
        "currency" => CurrencyKind.Fiat,
        "metal" => CurrencyKind.Metal,
        "crypto" => CurrencyKind.Crypto,
        _ => null
    };

    private static string? SymbolOrNull(CurrencyItem item) =>
        string.IsNullOrEmpty(item.Symbol) ? null : item.Symbol;

    private static List<CurrencyInfo> Sort(List<CurrencyInfo> list)
    {
        list.Sort((a, b) => string.CompareOrdinal(a.Code.Value, b.Code.Value));
        return list;
    }
}
