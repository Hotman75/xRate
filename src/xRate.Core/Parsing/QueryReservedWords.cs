using System.Globalization;
using xRate.Core.Currencies;

namespace xRate.Core.Parsing;

/// <summary>
/// Words the query parser reads as something other than a currency code: word connectors ("to", "en", "vers",
/// "nach"…, <see cref="CurrencyAliases.IsConnector"/>), date clause words ("on", "at", "le", "au", "du", "as of",
/// "yesterday", "hier") and month names (English and French, plus the month names of the interface languages and of
/// the current culture, as <c>QueryMonthNames</c> reads them). Case- and accent-insensitive, no I/O.
/// Used to avoid completing the start of such a word into a currency code ("ma" is not the start of MAD in
/// "on 1 ma").
/// </summary>
public static class QueryReservedWords
{
    /// <summary>Cultures of the interface languages whose month names are always reserved.</summary>
    private static readonly string[] InterfaceCultures = ["en-US", "fr-FR", "de-DE", "es-ES", "pt-BR"];

    private static readonly string[] AlwaysReserved = BuildAlwaysReserved();

    /// <summary>
    /// True when <paramref name="word"/> is a reserved word or the start of one ("ma" → "march", "ye" → "yesterday",
    /// "ve" → "vers").
    /// </summary>
    public static bool StartsReservedWord(string? word)
    {
        if (string.IsNullOrWhiteSpace(word)) return false;
        string prefix = CurrencyAliases.NormalizeWord(word.Trim());

        foreach (string reserved in AlwaysReserved)
        {
            if (reserved.StartsWith(prefix, StringComparison.Ordinal)) return true;
        }
        foreach (string month in QueryMonthNames.Keys(CultureInfo.CurrentCulture))
        {
            if (month.StartsWith(prefix, StringComparison.Ordinal)) return true;
        }
        return false;
    }

    private static string[] BuildAlwaysReserved()
    {
        var words = new HashSet<string>(StringComparer.Ordinal);
        words.UnionWith(CurrencyAliases.ConnectorKeys);
        foreach (string connector in QueryDateParser.WordConnectors) words.Add(CurrencyAliases.NormalizeWord(connector));
        words.Add("as");
        words.Add("of");
        foreach (string yesterday in QueryDateReader.Yesterday) words.Add(CurrencyAliases.NormalizeWord(yesterday));
        foreach (string name in InterfaceCultures)
        {
            CultureInfo culture;
            try
            {
                culture = CultureInfo.GetCultureInfo(name);
            }
            catch (CultureNotFoundException)
            {
                continue; // invariant globalization: the fixed English and French names remain
            }
            words.UnionWith(QueryMonthNames.Keys(culture));
        }
        words.Remove(string.Empty);
        return [.. words];
    }
}
