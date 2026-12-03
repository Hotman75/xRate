using System.Globalization;
using System.Text.Json;
using xRate.Core.Settings;
using xRate.Core.Tests.TestUtilities;

namespace xRate.Core.Tests.Settings;

/// <summary>Phase 11 : champs IsChartCompare et ComparedFavorites de preferences.json (défauts, nettoyage, aller-retour).</summary>
public sealed class ComparedFavoritesPreferencesTests : IDisposable
{
    private static readonly DateTimeOffset Start = new(2026, 12, 3, 12, 0, 0, TimeSpan.Zero);

    private readonly TempDirectory _temp = new();

    public void Dispose() => _temp.Dispose();

    private string PreferencesPath => _temp.File("preferences.json");

    private PreferencesService Create() =>
        new(PreferencesPath, _temp.File("settings.json"), new ManualTimeProvider(Start), new RegionInfo("FR"));

    [Fact]
    public void Defaults_CompareOff_NoComparedFavorites()
    {
        var p = new AppPreferences();

        Assert.False(p.IsChartCompare);
        Assert.Empty(p.ComparedFavorites);
    }

    [Fact]
    public void FileWithoutTheNewFields_ReadsDefaults()
    {
        File.WriteAllText(PreferencesPath, """{ "SchemaVersion": 2, "SourceCurrency": "GBP", "Favorites": ["USD", "JPY"] }""");

        var current = Create().Current;

        Assert.False(current.IsChartCompare);
        Assert.Empty(current.ComparedFavorites);
        Assert.Equal(["USD", "JPY"], current.Favorites);
    }

    [Fact]
    public void HandEditedList_IsSanitized()
    {
        File.WriteAllText(PreferencesPath, """
            {
              "SchemaVersion": 2,
              "Favorites": ["USD", "GBP", "JPY", "CHF", "XAU", "CAD"],
              "IsChartCompare": true,
              "ComparedFavorites": [" gbp ", "GBP", "ZZZ", null, "EUR", "jpy", "chf", "xau", "cad"]
            }
            """);

        var current = Create().Current;

        Assert.True(current.IsChartCompare);
        Assert.Equal(["GBP", "JPY", "CHF", "XAU"], current.ComparedFavorites);
    }

    [Fact]
    public void NullList_BecomesEmpty()
    {
        File.WriteAllText(PreferencesPath, """{ "Favorites": ["USD"], "ComparedFavorites": null }""");

        Assert.Empty(Create().Current.ComparedFavorites);
    }

    [Fact]
    public void Sanitizer_KeepsOnlyFavorites_AtMostFour()
    {
        var cleaned = PreferencesSanitizer.SanitizeCompared(["usd", "XXX1", "GBP", "usd", "JPY", "CHF", "CAD"], ["USD", "GBP", "JPY", "CHF", "CAD"]);

        Assert.Equal(["USD", "GBP", "JPY", "CHF"], cleaned);
        Assert.Empty(PreferencesSanitizer.SanitizeCompared(null, ["USD"]));
    }

    [Fact]
    public void Sanitize_FavoriteRemoved_DropsItFromTheComparison()
    {
        var p = new AppPreferences { Favorites = ["USD", "GBP"], ComparedFavorites = ["GBP", "JPY"] };

        Assert.Equal(["GBP"], PreferencesSanitizer.Sanitize(p).ComparedFavorites);
    }

    [Fact]
    public async Task RoundTrip_KeepsTheFields()
    {
        var service = Create();
        var p = service.Current;
        p.Favorites = ["USD", "GBP", "JPY"];
        p.IsChartCompare = true;
        p.ComparedFavorites = ["JPY", "GBP"];
        await service.SaveAsync(p, TestContext.Current.CancellationToken);

        string json = File.ReadAllText(PreferencesPath);
        var reread = JsonSerializer.Deserialize(json, PreferencesJsonContext.Default.AppPreferences)!;

        Assert.True(reread.IsChartCompare);
        Assert.Equal(["JPY", "GBP"], reread.ComparedFavorites);
        Assert.Equal(["JPY", "GBP"], Create().Current.ComparedFavorites);
    }
}
