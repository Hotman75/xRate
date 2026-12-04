using System.Globalization;
using System.Text.Json;
using xRate.Core.Settings;
using xRate.Core.Tests.TestUtilities;

namespace xRate.Core.Tests.Settings;

/// <summary>
/// Champs IsChartCompare et CompareSelection de preferences.json (docs/v2/RETOURS-TESTS.md §1.2) : null par défaut,
/// aller-retour null / [] / liste, nettoyage, ancienne clé ComparedFavorites ignorée.
/// </summary>
public sealed class CompareSelectionPreferencesTests : IDisposable
{
    private static readonly DateTimeOffset Start = new(2026, 12, 3, 12, 0, 0, TimeSpan.Zero);

    private readonly TempDirectory _temp = new();

    public void Dispose() => _temp.Dispose();

    private string PreferencesPath => _temp.File("preferences.json");

    private PreferencesService Create() =>
        new(PreferencesPath, _temp.File("settings.json"), new ManualTimeProvider(Start), new RegionInfo("FR"));

    [Fact]
    public void Defaults_CompareOff_NoExplicitChoice()
    {
        var p = new AppPreferences();

        Assert.False(p.IsChartCompare);
        Assert.Null(p.CompareSelection);
    }

    [Fact]
    public void FileWithoutTheNewFields_ReadsDefaults()
    {
        File.WriteAllText(PreferencesPath, """{ "SchemaVersion": 2, "SourceCurrency": "GBP", "Favorites": ["USD", "JPY"] }""");

        var current = Create().Current;

        Assert.False(current.IsChartCompare);
        Assert.Null(current.CompareSelection);
        Assert.Equal(["USD", "JPY"], current.Favorites);
    }

    [Fact]
    public void OldComparedFavoritesKey_IsIgnored()
    {
        File.WriteAllText(PreferencesPath, """
            {
              "SchemaVersion": 2,
              "Favorites": ["USD", "GBP", "JPY"],
              "IsChartCompare": true,
              "ComparedFavorites": ["GBP", "JPY"]
            }
            """);

        var current = Create().Current;

        Assert.True(current.IsChartCompare);
        Assert.Null(current.CompareSelection);
        Assert.Equal(["USD", "GBP", "JPY"], current.Favorites);
    }

    [Fact]
    public void HandEditedList_IsSanitized()
    {
        File.WriteAllText(PreferencesPath, """
            {
              "SchemaVersion": 2,
              "Favorites": ["USD", "GBP", "JPY", "CHF", "XAU", "CAD"],
              "IsChartCompare": true,
              "CompareSelection": [" gbp ", "GBP", "ZZZ", null, "EUR", "jpy", "chf", "xau", "cad"]
            }
            """);

        var current = Create().Current;

        Assert.True(current.IsChartCompare);
        Assert.Equal(["GBP", "JPY", "CHF", "XAU"], current.CompareSelection);
    }

    [Fact]
    public void NullList_StaysNull()
    {
        File.WriteAllText(PreferencesPath, """{ "Favorites": ["USD"], "CompareSelection": null }""");

        Assert.Null(Create().Current.CompareSelection);
    }

    [Fact]
    public void EmptyList_StaysEmpty()
    {
        File.WriteAllText(PreferencesPath, """{ "Favorites": ["USD"], "CompareSelection": [] }""");

        var selection = Create().Current.CompareSelection;

        Assert.NotNull(selection);
        Assert.Empty(selection);
    }

    [Fact]
    public void Sanitizer_KeepsOnlyFavorites_AtMostFour_NullKept()
    {
        var cleaned = PreferencesSanitizer.SanitizeCompareSelection(
            ["usd", "XXX1", "GBP", "usd", "JPY", "CHF", "CAD"], ["USD", "GBP", "JPY", "CHF", "CAD"]);

        Assert.Equal(["USD", "GBP", "JPY", "CHF"], cleaned);
        Assert.Null(PreferencesSanitizer.SanitizeCompareSelection(null, ["USD"]));
        Assert.Empty(PreferencesSanitizer.SanitizeCompareSelection([], ["USD"])!);
    }

    [Fact]
    public void Sanitize_FavoriteRemoved_DropsItFromTheSelection()
    {
        var p = new AppPreferences { Favorites = ["USD", "GBP"], CompareSelection = ["GBP", "JPY"] };

        Assert.Equal(["GBP"], PreferencesSanitizer.Sanitize(p).CompareSelection);
    }

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("JPY,GBP")]
    public async Task RoundTrip_KeepsTheFields(string? stored)
    {
        List<string>? selection = stored is null ? null : [.. stored.Split(',', StringSplitOptions.RemoveEmptyEntries)];
        var service = Create();
        var p = service.Current;
        p.Favorites = ["USD", "GBP", "JPY"];
        p.IsChartCompare = true;
        p.CompareSelection = selection;
        await service.SaveAsync(p, TestContext.Current.CancellationToken);

        string json = File.ReadAllText(PreferencesPath);
        var reread = JsonSerializer.Deserialize(json, PreferencesJsonContext.Default.AppPreferences)!;

        Assert.True(reread.IsChartCompare);
        Assert.Equal(selection, reread.CompareSelection);
        Assert.Equal(selection, Create().Current.CompareSelection);
        Assert.DoesNotContain("ComparedFavorites", json, StringComparison.Ordinal);
    }
}
