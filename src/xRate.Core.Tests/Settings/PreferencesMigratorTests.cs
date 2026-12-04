using System.Globalization;
using xRate.Core.Services;
using xRate.Core.Settings;
using xRate.Core.Tests.TestUtilities;

namespace xRate.Core.Tests.Settings;

public class PreferencesMigratorTests
{
    private static readonly DateTimeOffset Start = new(2026, 11, 30, 12, 0, 0, TimeSpan.Zero);

    [Fact]
    public void FromLegacy_UsesDefaultFromAsSourceAndDefaultToAsFirstFavorite()
    {
        var prefs = PreferencesMigrator.FromLegacy(new UserSettings { DefaultFrom = "EUR", DefaultTo = "JPY" }, new RegionInfo("FR"));

        Assert.Equal(AppPreferences.CurrentSchemaVersion, prefs.SchemaVersion);
        Assert.Equal("EUR", prefs.SourceCurrency);
        Assert.Equal(["JPY", "USD", "GBP", "CHF"], prefs.Favorites);
    }

    [Fact]
    public void FromLegacy_DeduplicatesSuggestions()
    {
        var prefs = PreferencesMigrator.FromLegacy(new UserSettings { DefaultFrom = "EUR", DefaultTo = "USD" }, new RegionInfo("FR"));

        Assert.Equal(["USD", "GBP", "CHF"], prefs.Favorites);
    }

    [Fact]
    public void FromLegacy_ExcludesSourceFromSuggestions()
    {
        var prefs = PreferencesMigrator.FromLegacy(new UserSettings { DefaultFrom = "USD", DefaultTo = "EUR" }, new RegionInfo("FR"));

        Assert.Equal("USD", prefs.SourceCurrency);
        Assert.Equal(["EUR", "GBP", "CHF"], prefs.Favorites);
    }

    [Fact]
    public void FromLegacy_SameFromAndTo_DoesNotAddSourceAsFavorite()
    {
        var prefs = PreferencesMigrator.FromLegacy(new UserSettings { DefaultFrom = "USD", DefaultTo = "usd" }, new RegionInfo("US"));

        Assert.Equal("USD", prefs.SourceCurrency);
        Assert.Equal(["EUR", "GBP", "CAD"], prefs.Favorites);
    }

    [Fact]
    public void FromLegacy_InvalidCodes_FallBackToRegion()
    {
        var prefs = PreferencesMigrator.FromLegacy(new UserSettings { DefaultFrom = "ZZZ", DefaultTo = "../x" }, new RegionInfo("JP"));

        Assert.Equal("JPY", prefs.SourceCurrency);
        Assert.Equal(["USD", "EUR", "CNY"], prefs.Favorites);
    }

    [Fact]
    public void FromLegacy_WithoutV1_UsesRegion()
    {
        var prefs = PreferencesMigrator.FromLegacy(null, new RegionInfo("GB"));

        Assert.Equal("GBP", prefs.SourceCurrency);
        Assert.Equal(["EUR", "USD"], prefs.Favorites);
    }

    [Fact]
    public void FromLegacy_WithoutV1_KeepsFreshInstallCountInEveryRegion()
    {
        foreach (var region in RegionDefaults.KnownRegions)
        {
            var prefs = PreferencesMigrator.FromLegacy(null, new RegionInfo(region));

            Assert.Equal(RegionDefaults.FreshInstallFavoriteCount, prefs.Favorites.Count);
            Assert.Equal(RegionDefaults.For(region).Favorites.Take(RegionDefaults.FreshInstallFavoriteCount), prefs.Favorites);
        }
    }

    [Fact]
    public void FromLegacy_WithV1_KeepsV1FavoriteAndAllSuggestions()
    {
        var prefs = PreferencesMigrator.FromLegacy(new UserSettings { DefaultFrom = "GBP", DefaultTo = "JPY" }, new RegionInfo("FR"));

        Assert.Equal(["JPY", "USD", "CHF"], prefs.Favorites);
    }

    [Fact]
    public void Upgrade_OlderSchema_SetsCurrentVersion()
    {
        var prefs = new AppPreferences { SchemaVersion = 0 };

        Assert.True(PreferencesMigrator.Upgrade(prefs));
        Assert.Equal(AppPreferences.CurrentSchemaVersion, prefs.SchemaVersion);
    }

    [Fact]
    public void Upgrade_CurrentOrNewerSchema_IsUntouched()
    {
        var current = new AppPreferences();
        var newer = new AppPreferences { SchemaVersion = AppPreferences.CurrentSchemaVersion + 1 };

        Assert.False(PreferencesMigrator.Upgrade(current));
        Assert.False(PreferencesMigrator.Upgrade(newer));
        Assert.Equal(AppPreferences.CurrentSchemaVersion + 1, newer.SchemaVersion);
    }

    [Fact]
    public async Task Service_MigratesFromSettingsJson_WithoutTouchingIt()
    {
        using var temp = new TempDirectory();
        string settingsPath = temp.File("settings.json");
        // v1 format as written by the old extension (BOM, CRLF, free spacing): must stay byte-for-byte identical.
        byte[] original = [0xEF, 0xBB, 0xBF, .. "{\r\n  \"DefaultFrom\": \"CHF\",\r\n  \"DefaultTo\":\"JPY\"\r\n}"u8.ToArray()];
        File.WriteAllBytes(settingsPath, original);
        var stampBefore = File.GetLastWriteTimeUtc(settingsPath);

        var service = new PreferencesService(temp.File("preferences.json"), settingsPath, new ManualTimeProvider(Start), new RegionInfo("FR"));
        var prefs = service.Current;
        Assert.Equal("CHF", prefs.SourceCurrency);
        Assert.Equal(["JPY", "USD", "GBP"], prefs.Favorites);

        prefs.Favorites.Add("CAD");
        await service.SaveAsync(prefs, TestContext.Current.CancellationToken);

        Assert.Equal(original, File.ReadAllBytes(settingsPath));
        Assert.Equal(stampBefore, File.GetLastWriteTimeUtc(settingsPath));
        Assert.True(File.Exists(temp.File("preferences.json")));
    }

    [Fact]
    public async Task Service_ExistingPreferences_IgnoreSettingsJson()
    {
        using var temp = new TempDirectory();
        File.WriteAllText(temp.File("settings.json"), """{ "DefaultFrom": "CHF", "DefaultTo": "JPY" }""");
        var first = new PreferencesService(temp.File("preferences.json"), temp.File("settings.json"), new ManualTimeProvider(Start), new RegionInfo("FR"));
        await first.SaveAsync(new AppPreferences { SourceCurrency = "CAD", Favorites = ["USD"] }, TestContext.Current.CancellationToken);

        var second = new PreferencesService(temp.File("preferences.json"), temp.File("settings.json"), new ManualTimeProvider(Start), new RegionInfo("FR"));

        Assert.Equal("CAD", second.Current.SourceCurrency);
        Assert.Equal(["USD"], second.Current.Favorites);
    }
}
