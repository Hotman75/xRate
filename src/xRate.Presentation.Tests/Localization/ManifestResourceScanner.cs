using System.Text.RegularExpressions;

namespace xRate.Presentation.Tests.Localization;

/// <summary>Collects the <c>ms-resource:</c> references of the manifests.</summary>
internal static partial class ManifestResourceScanner
{
    public static IReadOnlySet<string> Keys()
    {
        var keys = new HashSet<string>(StringComparer.Ordinal);
        foreach (var path in RepoPaths.Manifests().Where(File.Exists))
        {
            foreach (Match m in Reference().Matches(File.ReadAllText(path)))
            {
                keys.Add(m.Groups[1].Value.TrimStart('/').Replace("Resources/", string.Empty, StringComparison.Ordinal));
            }
        }

        return keys;
    }

    [GeneratedRegex(@"ms-resource:([\w./]+)")]
    private static partial Regex Reference();
}
