using System.Text.RegularExpressions;

namespace xRate.Presentation.Tests.Localization;

/// <summary>
/// Contrôle 8.3, test 4 côté extension (PHASE8 §6, T8) : balayage des clés lues par le code de <c>src/xRateExt</c>
/// (<c>Loc.Get("…")</c>, <c>ResourceFormat.Get("…")</c>, <c>T("…")</c> de <c>SettingsPage</c>, y compris les deux
/// branches d'un <c>cond ? "A" : "B"</c>) comparées au resw en-US de l'extension, dans les deux sens.
/// Plus strict que <see cref="OrphanKeyTests"/> (test 5), qui accepte un littéral de n'importe quel projet.
/// </summary>
[Trait("Localization", "true")]
public partial class ExtensionKeyScanTests
{
    /// <summary>Garde-fou contre un balayage cassé (l'extension lit environ 70 clés).</summary>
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

    /// <summary>Clés littérales passées en premier argument des lecteurs de resw de l'extension.</summary>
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

    /// <summary>Premier argument (sans virgule ni parenthèse) de <c>Loc.Get(</c>, <c>ResourceFormat.Get(</c> ou <c>T(</c>.</summary>
    [GeneratedRegex(@"(?:\bLoc\.Get|\bResourceFormat\.Get|(?<![\w.])T)\(\s*(?<arg>[^,()]+?)\s*[,)]")]
    private static partial Regex KeyCall();

    [GeneratedRegex("\"([A-Za-z][A-Za-z0-9_]*)\"")]
    private static partial Regex KeyLiteral();

    [GeneratedRegex(@"ms-resource:([\w./]+)")]
    private static partial Regex ManifestReference();
}
