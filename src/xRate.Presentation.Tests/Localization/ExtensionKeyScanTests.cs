using System.Text.RegularExpressions;

namespace xRate.Presentation.Tests.Localization;

/// <summary>
/// Extension-side check: scan of the keys read by the code of <c>src/xRateExt</c>
/// (<c>Loc.Get("...")</c>, <c>ResourceFormat.Get("...")</c>, <c>T("...")</c> of <c>SettingsPage</c>, including both
/// branches of a <c>cond ? "A" : "B"</c>) compared with the extension's en-US resw, in both directions.
/// Stricter than <see cref="OrphanKeyTests"/>, which accepts a literal from any project.
/// </summary>
[Trait("Localization", "true")]
public partial class ExtensionKeyScanTests
{
    /// <summary>Safeguard against a broken scan (the extension reads about 70 keys).</summary>
    private const int MinimumExpectedKeys = 50;

    [Fact]
    public void Scan_FindsTheExtensionKeys()
    {
        var keys = ScanCodeKeys();

        Assert.True(keys.Count >= MinimumExpectedKeys, $"Balayage : {keys.Count} clés seulement, motif à revoir");
        Assert.Contains("NoRatesBefore", keys);
        Assert.Contains("SyncSyncedCapitalized", keys);
        Assert.Contains("SyncSynced", keys);
        Assert.Contains("SaveSettings", keys);
    }

    [Fact]
    public void EveryKeyReadByTheExtension_ExistsInEnglishResw()
    {
        var resw = ReswSurfaces.Load(ReswSurfaces.Ext, DeliveredLanguages.English);

        var missing = ScanCodeKeys().Where(k => !resw.ByKey.ContainsKey(k)).Order().ToList();

        Assert.True(missing.Count == 0, $"Clés lues par l'extension absentes du resw en-US : [{string.Join(", ", missing)}]");
    }

    [Fact]
    public void EveryEnglishReswKey_IsReadByTheExtensionOrItsManifest()
    {
        var resw = ReswSurfaces.Load(ReswSurfaces.Ext, DeliveredLanguages.English);
        var used = ScanCodeKeys();
        used.UnionWith(ManifestKeys(Path.Combine(RepoPaths.ExtProject, "Package.appxmanifest")));

        var orphans = resw.Keys.Where(k => !used.Contains(k)).Order().ToList();

        Assert.True(orphans.Count == 0, $"Clés orphelines du resw en-US de l'extension : [{string.Join(", ", orphans)}]");
    }

    [Fact]
    public void ManifestResources_OfTheExtension_ExistInEnglishResw()
    {
        var resw = ReswSurfaces.Load(ReswSurfaces.Ext, DeliveredLanguages.English);
        var keys = ManifestKeys(Path.Combine(RepoPaths.ExtProject, "Package.appxmanifest"));

        Assert.Contains("Manifest_ExtDescription", keys);
        var missing = keys.Where(k => !resw.ByKey.ContainsKey(k)).Order().ToList();
        Assert.True(missing.Count == 0, $"ms-resource du manifeste absents du resw : [{string.Join(", ", missing)}]");
    }

    [Fact]
    public void ManifestResources_OfTheApp_ExistInEnglishResw()
    {
        var resw = ReswSurfaces.Load(ReswSurfaces.App, DeliveredLanguages.English);
        var keys = ManifestKeys(Path.Combine(RepoPaths.AppProject, "Package.appxmanifest"));

        Assert.Contains("Manifest_AppDescription", keys);
        var missing = keys.Where(k => !resw.ByKey.ContainsKey(k)).Order().ToList();
        Assert.True(missing.Count == 0, $"ms-resource du manifeste absents du resw : [{string.Join(", ", missing)}]");
    }

    /// <summary>Literal keys passed as the first argument of the extension's resw readers.</summary>
    internal static HashSet<string> ScanCodeKeys()
    {
        var keys = new HashSet<string>(StringComparer.Ordinal);
        foreach (var file in RepoPaths.SourceFiles("xRateExt"))
        {
            foreach (Match call in KeyCall().Matches(File.ReadAllText(file)))
            {
                foreach (Match literal in KeyLiteral().Matches(call.Groups["arg"].Value))
                {
                    keys.Add(literal.Groups[1].Value);
                }
            }
        }

        return keys;
    }

    private static HashSet<string> ManifestKeys(string manifestPath) =>
        ManifestReference().Matches(File.ReadAllText(manifestPath))
            .Select(m => m.Groups[1].Value.TrimStart('/').Replace("Resources/", string.Empty, StringComparison.Ordinal))
            .ToHashSet(StringComparer.Ordinal);

    /// <summary>First argument (without comma or parenthesis) of <c>Loc.Get(</c>, <c>ResourceFormat.Get(</c> or <c>T(</c>.</summary>
    [GeneratedRegex(@"(?:\bLoc\.Get|\bResourceFormat\.Get|(?<![\w.])T)\(\s*(?<arg>[^,()]+?)\s*[,)]")]
    private static partial Regex KeyCall();

    [GeneratedRegex("\"([A-Za-z][A-Za-z0-9_]*)\"")]
    private static partial Regex KeyLiteral();

    [GeneratedRegex(@"ms-resource:([\w./]+)")]
    private static partial Regex ManifestReference();
}
