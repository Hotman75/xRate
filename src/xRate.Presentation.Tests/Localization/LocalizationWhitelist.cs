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

    /// <summary>Vrai si une valeur traduite identique à l'anglais est acceptable.</summary>
    public static bool IsAllowedIdenticalToEnglish(string value) => IsInvariant(value);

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
