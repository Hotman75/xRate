using System.Text.RegularExpressions;

namespace xRate.Presentation.Tests.Localization;

/// <summary>Valeurs qui restent légitimement identiques à l'anglais ou en dur (PHASE8 §11).</summary>
internal static partial class LocalizationWhitelist
{
    /// <summary>Textes qui ne se traduisent pas (marque, formats, noms propres).</summary>
    private static readonly HashSet<string> Invariant = new(StringComparer.Ordinal)
    {
        "xRate", "CSV", "JSON", "Frankfurter", "Visa", "Mastercard", "Microsoft Store", "F2", "F5",
    };

    /// <summary>Noms de touches et mots internationaux identiques dans toutes les langues (glossaire §2, §3.3).</summary>
    private static readonly HashSet<string> SharedIdentical = new(StringComparer.Ordinal)
    {
        "Ctrl", "Alt", "Shift", "Win", "Fiat", "Total",
    };

    /// <summary>Mots identiques à l'anglais dans une langue donnée (même mot, même sens).</summary>
    private static readonly Dictionary<string, HashSet<string>> IdenticalByLanguage = new(StringComparer.OrdinalIgnoreCase)
    {
        // Phase 11: "Max" / "Maximum" (range segment) are the same words in French and German; "3M" as "1M" in German.
        ["fr-FR"] = new(StringComparer.Ordinal) { "Code", "Source", "Max", "Maximum" },
        ["de-DE"] = new(StringComparer.Ordinal) { "Code", "Name · Symbol", "System", "Bank", "Offline", "1W", "1M", "3M", "Max", "Maximum" },
        ["pt-BR"] = new(StringComparer.Ordinal) { "Offline", "Backup" },
    };

    /// <summary>Vrai si une valeur traduite identique à l'anglais est acceptable.</summary>
    public static bool IsAllowedIdenticalToEnglish(string value) => IsInvariant(value) || SharedIdentical.Contains(value.Trim());

    /// <summary>Vrai si une valeur traduite identique à l'anglais est acceptable pour la langue <paramref name="tag"/>.</summary>
    public static bool IsAllowedIdenticalToEnglish(string value, string tag) =>
        IsAllowedIdenticalToEnglish(value)
        || (IdenticalByLanguage.TryGetValue(tag, out var words) && words.Contains(value.Trim()));

    /// <summary>Vrai si un littéral XAML n'a pas à passer par une ressource.</summary>
    public static bool IsAllowedHardcoded(string value) => IsInvariant(value);

    private static bool IsInvariant(string value)
    {
        var v = value.Trim();
        return v.Length == 0
            || v.StartsWith('{')                       // {x:Bind}, {Binding}, {ThemeResource}, {StaticResource}...
            || Invariant.Contains(v)
            || IsoCode().IsMatch(v)                    // USD, EUR...
            || !v.Any(char.IsLetter);                  // %, middle dot, glyphes d'icône, nombres, symboles
    }

    [GeneratedRegex("^[A-Z]{3}$")]
    private static partial Regex IsoCode();
}
