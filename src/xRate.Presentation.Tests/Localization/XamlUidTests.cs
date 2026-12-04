using System.Text.RegularExpressions;

namespace xRate.Presentation.Tests.Localization;

/// <summary>Contrôle 8.3, tests 6 et 7 : x:Uid et textes en dur du XAML de l'app, hors Views/Legacy (PHASE8 §6).</summary>
[Trait("Localization", "true")]
public partial class XamlUidTests
{
    /// <summary>6a. Tout x:Uid a au moins une entrée en-US (clé <c>Uid.Propriété</c>).</summary>
    [Fact]
    public void EveryUid_HasAnEnglishEntry()
    {
        var uidsWithEntries = EnglishUidProperties().Keys.ToHashSet(StringComparer.Ordinal);
        var violations = AllUids()
            .Where(e => !uidsWithEntries.Contains(e.Uid!))
            .Select(e => $"{e.Location} x:Uid=\"{e.Uid}\" sans entrée en-US")
            .ToList();

        AssertNone(violations);
    }

    /// <summary>6b. Nom de la forme <c>&lt;Vue&gt;_&lt;Element&gt;</c>.</summary>
    [Fact]
    public void EveryUid_FollowsViewElementNaming()
    {
        var violations = AllUids()
            .Where(e => !UidName().IsMatch(e.Uid!))
            .Select(e => $"{e.Location} x:Uid=\"{e.Uid}\" hors forme <Vue>_<Element>")
            .ToList();

        AssertNone(violations);
    }

    /// <summary>6c. Chaque propriété d'une entrée est posée en ligne sur l'élément, avec la même valeur en-US.</summary>
    [Fact]
    public void EveryUidProperty_IsInlineWithEnglishValue()
    {
        var entries = EnglishUidProperties();
        var violations = new List<string>();
        foreach (var element in AllUids())
        {
            if (!entries.TryGetValue(element.Uid!, out var properties))
            {
                continue; // couvert par 6a
            }

            foreach (var (property, value) in properties)
            {
                if (!element.Attributes.TryGetValue(property, out var inline))
                {
                    violations.Add($"{element.Location} x:Uid=\"{element.Uid}\" : {property} absente en ligne");
                }
                else if (inline != value)
                {
                    violations.Add($"{element.Location} x:Uid=\"{element.Uid}\" : {property} en ligne « {inline} » ≠ en-US « {value} »");
                }
            }
        }

        AssertNone(violations);
    }

    /// <summary>7. Aucun attribut de texte en dur sans x:Uid, hors liste blanche.</summary>
    [Fact]
    public void NoHardcodedTextAttribute_WithoutUid()
    {
        var violations = RepoPaths.AppXamlFiles()
            .SelectMany(XamlUidScanner.ScanElements)
            .Where(e => e.Uid is null)
            .SelectMany(e => XamlUidScanner.TextAttributesOf(e)
                .Where(a => !LocalizationWhitelist.IsAllowedHardcoded(a.Value))
                .Select(a => $"{e.Location} <{e.ElementName}> {a.Key}=\"{a.Value}\" sans x:Uid"))
            .ToList();

        AssertNone(violations);
    }

    /// <summary>Entrées en-US de l'app regroupées par x:Uid : propriété (préfixe <c>[using:...]</c> retiré) vers valeur.</summary>
    private static Dictionary<string, Dictionary<string, string>> EnglishUidProperties()
    {
        var resw = ReswSurfaces.Load(ReswSurfaces.App, DeliveredLanguages.English);
        var result = new Dictionary<string, Dictionary<string, string>>(StringComparer.Ordinal);
        foreach (var entry in resw.Entries)
        {
            var dot = entry.Key.IndexOf('.', StringComparison.Ordinal);
            if (dot <= 0)
            {
                continue; // clé de code
            }

            var uid = entry.Key[..dot];
            var property = UsingPrefix().Replace(entry.Key[(dot + 1)..], string.Empty);
            if (!result.TryGetValue(uid, out var properties))
            {
                result[uid] = properties = new Dictionary<string, string>(StringComparer.Ordinal);
            }

            properties[property] = entry.Value;
        }

        return result;
    }

    private static List<XamlElement> AllUids() =>
        RepoPaths.AppXamlFiles().SelectMany(XamlUidScanner.ScanUids).ToList();

    private static void AssertNone(List<string> violations) =>
        Assert.True(
            violations.Count == 0,
            $"{violations.Count} violation(s) :{Environment.NewLine}{string.Join(Environment.NewLine, violations)}");

    [GeneratedRegex(@"^[A-Z][A-Za-z0-9]*_[A-Z][A-Za-z0-9]*$")]
    private static partial Regex UidName();

    [GeneratedRegex(@"^\[using:[^\]]+\]")]
    private static partial Regex UsingPrefix();
}
