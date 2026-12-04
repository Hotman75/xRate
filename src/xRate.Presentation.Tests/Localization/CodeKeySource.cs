using System.Text.RegularExpressions;

namespace xRate.Presentation.Tests.Localization;

/// <summary>
/// Source of the resw keys consumed by the code (injection point of the orphan test).
/// An implementation may provide its own (keys actually requested by ResourceAppTexts) via <see cref="CodeKeySources.Current"/>.
/// </summary>
internal interface ICodeKeySource
{
    /// <summary>True if the code consumes this resw key.</summary>
    bool Consumes(string key);
}

/// <summary>Injection point; by default, the simple scan <see cref="SourceScanCodeKeySource"/>.</summary>
internal static class CodeKeySources
{
    public static ICodeKeySource Current { get; set; } = new SourceScanCodeKeySource();
}

/// <summary>
/// Simple scan: string literals, <c>nameof(X)</c>, prefixes of interpolated strings
/// and <c>string X</c> members of the <c>I*Texts</c> interfaces, in the sources outside test projects.
/// A key <c>X_One</c> / <c>X_Other</c> counts as consumed if <c>X</c> is.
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
