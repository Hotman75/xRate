using System.Globalization;
using xRate.Core.Currencies;
using xRate.Core.Models;
using xRate.Presentation.Conversions;
using xRate.Presentation.Localization;
using xRate.Presentation.Tests.Text.Resources;
using xRate.Presentation.Text;
using xRate.Presentation.Text.Resources;
using xRate.Presentation.Tray;

namespace xRate.Presentation.Tests.Localization;

/// <summary>Contrôle 8.3, tests 9 et 10 (PHASE8 §6).</summary>
[Trait("Localization", "true")]
public class SharedKeyTests
{
    /// <summary>ST_DisplayName des manifestes (AppxManifestTypes.xsd) : 1 à 256 caractères.</summary>
    private const int ManifestDisplayNameMax = 256;

    /// <summary>ST_Description des manifestes (AppxManifestTypes.xsd) : 1 à 2048 caractères.</summary>
    private const int ManifestDescriptionMax = 2048;

    /// <summary>Date la plus longue en toutes lettres (mercredi, septembre, deux chiffres au jour).</summary>
    private static readonly DateOnly LongestDate = new(2026, 9, 30);

    /// <summary>9. Les clés partagées app/extension (Sync*, NoRatesBefore) ont la même valeur, pour chaque langue.</summary>
    [Theory]
    [MemberData(nameof(Languages))]
    public void SharedKeys_HaveSameValueInAppAndExtension(string tag)
    {
        var app = ReswSurfaces.Load(ReswSurfaces.App, tag);
        var ext = ReswSurfaces.Load(ReswSurfaces.Ext, tag);

        var different = ext.Entries
            .Where(e => IsShared(e.Key) && app.ByKey.TryGetValue(e.Key, out var other) && other.Value != e.Value)
            .Select(e => $"{e.Key} (app « {app.ByKey[e.Key].Value} » / extension « {e.Value} »)")
            .Order()
            .ToList();

        Assert.True(different.Count == 0, $"{tag} : valeurs différentes {string.Join(" ; ", different)}");
    }

    /// <summary>
    /// 10a. Infobulle de l'icône : titre, trois lignes de taux usuelles et la ligne d'état la plus longue tiennent
    /// en 127 caractères sans que <see cref="TrayToolTipBuilder"/> ait à retirer de ligne, pour chaque langue.
    /// </summary>
    [Theory]
    [MemberData(nameof(Languages))]
    public void TrayToolTip_FitsWithoutDroppingLines(string tag)
    {
        var culture = CultureOf(tag);
        var texts = new ResourceAppTexts(ReswStringSource.FromAppResw(tag), EnglishAppTexts.Instance, () => culture);
        string[] rateLines =
        [
            TrayToolTipBuilder.RateLine(CurrencyCode.Parse("EUR"), 1.0842, CurrencyCode.Parse("USD"), culture),
            TrayToolTipBuilder.RateLine(CurrencyCode.Parse("EUR"), 0.8571, CurrencyCode.Parse("GBP"), culture),
            TrayToolTipBuilder.RateLine(CurrencyCode.Parse("EUR"), 163.27, CurrencyCode.Parse("JPY"), culture),
        ];
        string[] statusLines =
        [
            texts.RatesOf(ConversionDateFormatter.LongDate(LongestDate, culture)),
            TrayToolTipBuilder.StatusLine(SyncStatus.Offline, LongestDate, texts, culture)!,
            TrayToolTipBuilder.StatusLine(SyncStatus.Ok, LongestDate, texts, culture)!,
        ];

        foreach (string status in statusLines)
        {
            string tip = TrayToolTipBuilder.Build(texts.TrayToolTip, rateLines, status);
            string expected = string.Join(TrayToolTipBuilder.NewLine, [texts.TrayToolTip, .. rateLines, status]);

            Assert.True(tip.Length <= TrayToolTipBuilder.MaxLength, $"{tag} : {tip.Length} caractères");
            Assert.True(tip == expected, $"{tag} : lignes retirées ({expected.Length} caractères) « {expected} »");
        }
    }

    /// <summary>10b. Valeurs <c>Manifest_*</c> non vides et dans les limites du schéma des manifestes, pour chaque langue.</summary>
    [Theory]
    [MemberData(nameof(Matrix))]
    public void ManifestValues_RespectSchemaLimits(string surface, string tag)
    {
        var resw = ReswSurfaces.Load(surface, tag);
        var problems = new List<string>();
        foreach (var entry in resw.Entries.Where(e => e.Key.StartsWith("Manifest_", StringComparison.Ordinal)))
        {
            int max = entry.Key.EndsWith("DisplayName", StringComparison.Ordinal) ? ManifestDisplayNameMax : ManifestDescriptionMax;
            if (string.IsNullOrWhiteSpace(entry.Value)) problems.Add($"{entry.Key} vide");
            else if (entry.Value.Length > max) problems.Add($"{entry.Key} : {entry.Value.Length} > {max}");
        }

        Assert.True(problems.Count == 0, $"{surface}/{tag} : {string.Join(" ; ", problems)}");
    }

    /// <summary>10c. Chaque <c>ms-resource:</c> des manifestes a son entrée dans le resw du même projet (en-US).</summary>
    [Fact]
    public void ManifestReferences_ExistInTheirResw()
    {
        var keys = ManifestResourceScanner.Keys();
        var known = ReswSurfaces.Load(ReswSurfaces.App, DeliveredLanguages.English).Keys
            .Concat(ReswSurfaces.Load(ReswSurfaces.Ext, DeliveredLanguages.English).Keys)
            .ToHashSet(StringComparer.Ordinal);

        Assert.NotEmpty(keys);
        var missing = keys.Where(k => !known.Contains(k)).Order().ToList();
        Assert.True(missing.Count == 0, $"ms-resource sans entrée : {string.Join(", ", missing)}");
    }

    public static TheoryData<string> Languages() => DeliveredLanguages.Data();

    public static TheoryData<string, string> Matrix() => ReswSurfaces.Matrix();

    private static CultureInfo CultureOf(string tag) =>
        CultureInfo.GetCultureInfo(LanguageCatalog.Find(tag)?.FormatCulture ?? tag);

    private static bool IsShared(string key) =>
        key.StartsWith("Sync", StringComparison.Ordinal) || key == "NoRatesBefore";
}
