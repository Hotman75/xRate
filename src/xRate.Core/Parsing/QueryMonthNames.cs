using System.Globalization;
using xRate.Core.Currencies;

namespace xRate.Core.Parsing;

/// <summary>
/// Month names of the date clause: English and French, full and abbreviated, plus the names of the
/// query culture (<see cref="DateTimeFormatInfo.MonthNames"/>, genitive and abbreviated forms). Compared case- and
/// accent-insensitively, a final period ignored ("Mar.", "févr.").
/// </summary>
internal static class QueryMonthNames
{
    private static readonly Dictionary<string, int> Fixed = Build(
        ("january", 1), ("jan", 1), ("february", 2), ("feb", 2), ("march", 3), ("mar", 3), ("april", 4), ("apr", 4),
        ("may", 5), ("june", 6), ("jun", 6), ("july", 7), ("jul", 7), ("august", 8), ("aug", 8),
        ("september", 9), ("sep", 9), ("sept", 9), ("october", 10), ("oct", 10), ("november", 11), ("nov", 11),
        ("december", 12), ("dec", 12),
        ("janvier", 1), ("janv", 1), ("février", 2), ("févr", 2), ("fév", 2), ("mars", 3), ("avril", 4), ("avr", 4),
        ("mai", 5), ("juin", 6), ("juillet", 7), ("juil", 7), ("août", 8), ("septembre", 9), ("octobre", 10),
        ("novembre", 11), ("décembre", 12), ("déc", 12));

    /// <summary>Month number (1-12) of <paramref name="word"/>; false when it is not a month name.</summary>
    public static bool TryGet(string word, CultureInfo culture, out int month)
    {
        month = 0;
        string key = Key(word);
        if (key.Length == 0) return false;
        if (Fixed.TryGetValue(key, out month)) return true;

        DateTimeFormatInfo format = culture.DateTimeFormat;
        return TryFind(format.MonthNames, key, out month)
            || TryFind(format.MonthGenitiveNames, key, out month)
            || TryFind(format.AbbreviatedMonthNames, key, out month)
            || TryFind(format.AbbreviatedMonthGenitiveNames, key, out month);
    }

    /// <summary>
    /// Normalized keys of every month name <see cref="TryGet"/> accepts with <paramref name="culture"/> (fixed English
    /// and French names, then the culture's full, genitive and abbreviated names).
    /// </summary>
    internal static IEnumerable<string> Keys(CultureInfo culture)
    {
        foreach (string key in Fixed.Keys) yield return key;

        DateTimeFormatInfo format = culture.DateTimeFormat;
        foreach (string[] names in new[] { format.MonthNames, format.MonthGenitiveNames, format.AbbreviatedMonthNames, format.AbbreviatedMonthGenitiveNames })
        {
            for (int i = 0; i < names.Length && i < 12; i++)
            {
                if (!string.IsNullOrWhiteSpace(names[i])) yield return Key(names[i]);
            }
        }
    }

    private static bool TryFind(string[] names, string key, out int month)
    {
        month = 0;
        for (int i = 0; i < names.Length && i < 12; i++)
        {
            if (string.IsNullOrWhiteSpace(names[i]) || Key(names[i]) != key) continue;
            month = i + 1;
            return true;
        }
        return false;
    }

    private static string Key(string word) => CurrencyAliases.NormalizeWord(word.Trim().TrimEnd('.'));

    private static Dictionary<string, int> Build(params (string Name, int Month)[] names)
    {
        var table = new Dictionary<string, int>(StringComparer.Ordinal);
        foreach (var (name, month) in names) table[Key(name)] = month;
        return table;
    }
}
