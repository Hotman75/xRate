using System.Text.RegularExpressions;

namespace xRate.Presentation.Tests.Localization;

/// <summary>
/// Source des clés de resw consommées par le code (point d'injection du test d'orphelins).
/// T1 pourra fournir sa propre implémentation (clés réellement demandées par ResourceAppTexts) via <see cref="CodeKeySources.Current"/>.
/// </summary>
internal interface ICodeKeySource
{
    /// <summary>Vrai si le code consomme cette clé de resw.</summary>
    bool Consumes(string key);
}

/// <summary>Point d'injection ; par défaut, le balayage simple <see cref="SourceScanCodeKeySource"/>.</summary>
internal static class CodeKeySources
{
    public static ICodeKeySource Current { get; set; } = new SourceScanCodeKeySource();
}

/// <summary>
/// Balayage simple : littéraux de chaîne, <c>nameof(X)</c>, préfixes de chaînes interpolées
/// et membres <c>string X</c> des interfaces <c>I*Texts</c>, dans les sources hors projets de test.
/// Une clé <c>X_One</c> / <c>X_Other</c> compte comme consommée si <c>X</c> l'est.
/// </summary>
internal sealed partial class SourceScanCodeKeySource : ICodeKeySource
{
    private readonly HashSet<string> _names = new(StringComparer.Ordinal);
    private readonly List<string> _prefixes = [];

    public SourceScanCodeKeySource()
        : this(RepoPaths.SourceFiles("xRate.Presentation", "xRate.Core", "xRate.App", "xRateExt"))
    {
    }

    public SourceScanCodeKeySource(IEnumerable<string> files)
    {
        foreach (var file in files)
        {
            var text = File.ReadAllText(file);
            foreach (Match m in Literal().Matches(text))
            {
                _names.Add(m.Groups[1].Value);
            }

            foreach (Match m in NameOf().Matches(text))
            {
                _names.Add(m.Groups[1].Value);
            }

            foreach (Match m in InterpolatedPrefix().Matches(text))
            {
                _prefixes.Add(m.Groups[1].Value);
            }

            var name = Path.GetFileName(file);
            if (name.StartsWith('I') && name.EndsWith("Texts.cs", StringComparison.Ordinal))
            {
                foreach (Match m in InterfaceMember().Matches(text))
                {
                    _names.Add(m.Groups[1].Value);
                }
            }
        }
    }

    public bool Consumes(string key)
    {
        if (_names.Contains(key) || _prefixes.Any(p => key.StartsWith(p, StringComparison.Ordinal)))
        {
            return true;
        }

        foreach (var suffix in new[] { "_One", "_Other" })
        {
            if (key.EndsWith(suffix, StringComparison.Ordinal) && _names.Contains(key[..^suffix.Length]))
            {
                return true;
            }
        }

        return false;
    }

    [GeneratedRegex("\"([A-Za-z][A-Za-z0-9_]*)\"")]
    private static partial Regex Literal();

    [GeneratedRegex(@"nameof\(\s*(?:[\w.]*\.)?(\w+)\s*\)")]
    private static partial Regex NameOf();

    [GeneratedRegex("\\$\"([A-Za-z][A-Za-z0-9_]*)\\{")]
    private static partial Regex InterpolatedPrefix();

    [GeneratedRegex(@"\bstring\s+(\w+)\s*(?:\{|\(|=>)")]
    private static partial Regex InterfaceMember();
}
