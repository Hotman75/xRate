using System.Globalization;
using xRate.Core.History;
using xRate.Core.Settings;
using xRate.Core.Tests.TestUtilities;

namespace xRate.Core.Tests.Settings;

/// <summary>
/// preferences.json shared between the app and the extension. A value from a newer version
/// (unknown range) reads without exception or .bak on both sides; a truly unreadable file is backed up
/// to .bak by the app only, never by the extension.
/// </summary>
public sealed class PreferencesCohabitationTests : IDisposable
{
    private static readonly DateTimeOffset Start = new(2026, 12, 3, 12, 0, 0, TimeSpan.Zero);

    private readonly TempDirectory _temp = new();

    public void Dispose() => _temp.Dispose();

    private string PreferencesPath => _temp.File("preferences.json");

    private string BackupPath => PreferencesPath + ".bak";

    private PreferencesService App() =>
        new(PreferencesPath, _temp.File("settings.json"), new ManualTimeProvider(Start), new RegionInfo("FR"));

    private PreferencesService Extension() =>
        new(PreferencesPath, _temp.File("settings.json"), new ManualTimeProvider(Start), new RegionInfo("FR"), backUpCorruptFile: false);

    private void Write(string chartRange) => File.WriteAllText(PreferencesPath, $$"""
        {
          "SchemaVersion": 2,
          "SourceCurrency": "GBP",
          "Favorites": ["USD", "JPY", "CHF"],
          "SelectedFavorite": "JPY",
          "ChartRange": {{chartRange}}
        }
        """);

    [Fact]
    public void UnknownRange_Extension_ReadsMonth_KeepsFavorites_NoBackup()
    {
        Write("\"TenYears\"");

        var current = Extension().Current;

        Assert.Equal(HistoryRange.Month, current.ChartRange);
        Assert.Equal("GBP", current.SourceCurrency);
        Assert.Equal(["USD", "JPY", "CHF"], current.Favorites);
        Assert.Equal("JPY", current.SelectedFavorite);
        Assert.False(File.Exists(BackupPath));
    }

    [Fact]
    public void UnknownRange_App_ReadsMonth_NoBackup()
    {
        Write("\"TenYears\"");

        var current = App().Current;

        Assert.Equal(HistoryRange.Month, current.ChartRange);
        Assert.Equal(["USD", "JPY", "CHF"], current.Favorites);
        Assert.False(File.Exists(BackupPath));
    }

    [Theory]
    [InlineData("\"ThreeMonths\"", HistoryRange.ThreeMonths)]
    [InlineData("\"Max\"", HistoryRange.Max)]
    public void NewRanges_AreReadByBothSides(string value, HistoryRange expected)
    {
        Write(value);

        Assert.Equal(expected, App().Current.ChartRange);
        Assert.Equal(expected, Extension().Current.ChartRange);
        Assert.False(File.Exists(BackupPath));
    }

    [Fact]
    public void InvalidJson_App_WritesTheBackup_AsBefore()
    {
        const string garbage = "{ \"SourceCurrency\": \"USD\", oops";
        File.WriteAllText(PreferencesPath, garbage);

        var service = App();
        var current = service.Current;

        Assert.True(service.BacksUpCorruptFile);
        Assert.Equal("EUR", current.SourceCurrency); // initial preferences (region FR)
        Assert.Equal(garbage, File.ReadAllText(BackupPath));
    }

    [Fact]
    public void InvalidJson_Extension_ServesInitialPreferences_WithoutBackup()
    {
        File.WriteAllText(PreferencesPath, "{ \"SourceCurrency\": \"USD\", oops");

        var service = Extension();
        var current = service.Current;

        Assert.False(service.BacksUpCorruptFile);
        Assert.Equal("EUR", current.SourceCurrency);
        Assert.False(File.Exists(BackupPath));
    }

    [Fact]
    public void InvalidJson_Extension_NeverOverwritesTheAppBackup()
    {
        File.WriteAllText(BackupPath, "app backup");
        File.WriteAllText(PreferencesPath, "[1, 2]");

        _ = Extension().Current;

        Assert.Equal("app backup", File.ReadAllText(BackupPath));
    }
}
