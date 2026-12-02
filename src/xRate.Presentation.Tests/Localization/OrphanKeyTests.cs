namespace xRate.Presentation.Tests.Localization;

/// <summary>Contrôle 8.3, test 5 : aucune clé en-US orpheline (PHASE8 §6).</summary>
[Trait("Localization", "true")]
public class OrphanKeyTests
{
    /// <summary>
    /// Chaque clé en-US est consommée par un x:Uid présent (clé <c>Uid.Propriété</c>), un <c>ms-resource:</c> de manifeste
    /// ou une clé de code (<see cref="CodeKeySources.Current"/>, remplaçable par la source de T1).
    /// </summary>
    [Theory]
    [InlineData(ReswSurfaces.App)]
    [InlineData(ReswSurfaces.Ext)]
    public void EnglishKeys_AreConsumed(string surface)
    {
        var resw = ReswSurfaces.Load(surface, DeliveredLanguages.English);
        var uids = RepoPaths.AppXamlFiles(includeLegacy: true)
            .SelectMany(XamlUidScanner.ScanUids)
            .Select(e => e.Uid!)
            .ToHashSet(StringComparer.Ordinal);
        var manifestKeys = ManifestResourceScanner.Keys();
        var code = CodeKeySources.Current;

        var orphans = resw.Keys
            .Where(key => !IsUidKey(key, uids) && !manifestKeys.Contains(key) && !code.Consumes(key))
            .Order()
            .ToList();

        Assert.True(orphans.Count == 0, $"{surface} : clés orphelines [{string.Join(", ", orphans)}]");
    }

    private static bool IsUidKey(string key, HashSet<string> uids)
    {
        var dot = key.IndexOf('.', StringComparison.Ordinal);
        return dot > 0 && uids.Contains(key[..dot]);
    }
}
