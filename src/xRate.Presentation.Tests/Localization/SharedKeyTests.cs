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

/// <summary>Shared key and manifest checks.</summary>
[Trait("Localization", "true")]
public class SharedKeyTests
{
    /// <summary>ST_DisplayName of the manifests (AppxManifestTypes.xsd): 1 to 256 characters.</summary>
    private const int ManifestDisplayNameMax = 256;

    /// <summary>ST_Description of the manifests (AppxManifestTypes.xsd): 1 to 2048 characters.</summary>
    private const int ManifestDescriptionMax = 2048;

    /// <summary>Longest spelled-out date (Wednesday, September, two-digit day).</summary>
    private static readonly DateOnly LongestDate = new(2026, 9, 30);

    /// <summary>9. The app/extension shared keys (Sync*, NoRatesBefore) have the same value, for each language.</summary>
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
    /// 10a. Icon tooltip: title, three usual rate lines and the longest status line fit
    /// in 127 characters without <see cref="TrayToolTipBuilder"/> having to remove a line, for each language.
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

    /// <summary>10b. <c>Manifest_*</c> values non-empty and within the manifest schema limits, for each language.</summary>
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

    /// <summary>10c. Each <c>ms-resource:</c> of the manifests has its entry in the resw of the same project (en-US).</summary>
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
