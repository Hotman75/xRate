using System.Text.RegularExpressions;

namespace xRate.Presentation.Tests.Localization;

/// <summary>Values that legitimately stay identical to English or hard-coded.</summary>
internal static partial class LocalizationWhitelist
{
    /// <summary>Texts that are not translated (brand, formats, proper names).</summary>
    private static readonly HashSet<string> Invariant = new(StringComparer.Ordinal)
    {
        "xRate", "CSV", "JSON", "Frankfurter", "Visa", "Mastercard", "Microsoft Store", "F2", "F5",
    };

    /// <summary>Key names and international words identical in all languages.</summary>
    private static readonly HashSet<string> SharedIdentical = new(StringComparer.Ordinal)
    {
        "Ctrl", "Alt", "Shift", "Win", "Esc", "Fiat", "Total",
    };

    /// <summary>Words identical to English in a given language (same word, same meaning).</summary>
    private static readonly Dictionary<string, HashSet<string>> IdenticalByLanguage = new(StringComparer.OrdinalIgnoreCase)
    {
        // "Max" / "Maximum" (range segment) are the same words in French and German; "3M" as "1M" in German.
        ["fr-FR"] = new(StringComparer.Ordinal) { "Code", "Source", "Max", "Maximum", "Conversions" },
        ["de-DE"] = new(StringComparer.Ordinal) { "Code", "Name · Symbol", "System", "Bank", "Offline", "1W", "1M", "3M", "Max", "Maximum" },
        ["pt-BR"] = new(StringComparer.Ordinal) { "Offline", "Backup" },
    };

    /// <summary>True if a translated value identical to English is acceptable.</summary>
    public static bool IsAllowedIdenticalToEnglish(string value) => IsInvariant(value) || SharedIdentical.Contains(value.Trim());

    /// <summary>True if a translated value identical to English is acceptable for the language <paramref name="tag"/>.</summary>
    public static bool IsAllowedIdenticalToEnglish(string value, string tag) =>
        IsAllowedIdenticalToEnglish(value)
        || (IdenticalByLanguage.TryGetValue(tag, out var words) && words.Contains(value.Trim()));

    /// <summary>True if a XAML literal does not have to go through a resource.</summary>
    public static bool IsAllowedHardcoded(string value) => IsInvariant(value);

    private static bool IsInvariant(string value)
    {
        var v = value.Trim();
        return v.Length == 0
            || v.StartsWith('{')                       // {x:Bind}, {Binding}, {ThemeResource}, {StaticResource}...
            || Invariant.Contains(v)
            || IsoCode().IsMatch(v)                    // USD, EUR...
            || !v.Any(char.IsLetter);                  // %, middle dot, icon glyphs, numbers, symbols
    }

    [GeneratedRegex("^[A-Z]{3}$")]
    private static partial Regex IsoCode();
}
