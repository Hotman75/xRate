using System.Globalization;
using xRate.Core.Settings;
using xRate.Core.Tests.TestUtilities;

namespace xRate.Core.Tests.Settings;

/// <summary><see cref="PreferencesService.ReadLatestStored"/>: the preferences only when they come from a valid file.</summary>
public class PreferencesServiceStoredTests
{
    private static readonly DateTimeOffset Start = new(2026, 11, 30, 12, 0, 0, TimeSpan.Zero);

    private static PreferencesService Create(TempDirectory temp) =>
        new(temp.File("preferences.json"), temp.File("settings.json"), new ManualTimeProvider(Start), new RegionInfo("FR"),
            backUpCorruptFile: false);

    [Fact]
    public void MissingFile_Null_EvenThoughCurrentHasInitialPreferences()
    {
        using var temp = new TempDirectory();
        var service = Create(temp);

        Assert.Equal("EUR", service.Current.SourceCurrency);
        Assert.Null(service.ReadLatestStored());
        Assert.False(File.Exists(temp.File("preferences.json")));
    }

    [Fact]
    public void CorruptFile_Null()
    {
        using var temp = new TempDirectory();
        File.WriteAllText(temp.File("preferences.json"), "{ not json");

        Assert.Null(Create(temp).ReadLatestStored());
    }

    [Fact]
    public void ValidFile_ReturnsIt()
    {
        using var temp = new TempDirectory();
        File.WriteAllText(temp.File("preferences.json"),
            """{ "SchemaVersion": 2, "SourceCurrency": "EUR", "Favorites": ["USD", "GBP", "JPY", "CHF"] }""");

        var stored = Create(temp).ReadLatestStored();

        Assert.NotNull(stored);
        Assert.Equal("EUR", stored.SourceCurrency);
        Assert.Equal(["USD", "GBP", "JPY", "CHF"], stored.Favorites);
    }

    [Fact]
    public async Task AfterSave_ReturnsSavedPreferences()
    {
        using var temp = new TempDirectory();
        var service = Create(temp);
        Assert.Null(service.ReadLatestStored());

        await service.SaveAsync(new AppPreferences { SourceCurrency = "CHF", Favorites = ["EUR"] }, TestContext.Current.CancellationToken);

        Assert.Equal("CHF", service.ReadLatestStored()?.SourceCurrency);
    }

    [Fact]
    public async Task FailedSave_BecomesNull()
    {
        using var temp = new TempDirectory();
        string path = temp.File("preferences.json");
        File.WriteAllText(path, """{ "SchemaVersion": 2, "SourceCurrency": "EUR", "Favorites": ["USD"] }""");
        var service = Create(temp);
        Assert.NotNull(service.ReadLatestStored());

        using (new FileStream(path, FileMode.Open, FileAccess.Read, FileShare.None))
        {
            // The file cannot be replaced: Current holds preferences the file does not.
            await service.SaveAsync(new AppPreferences { SourceCurrency = "CHF", Favorites = ["EUR"] }, TestContext.Current.CancellationToken);

            Assert.Equal("CHF", service.Current.SourceCurrency);
            Assert.Null(service.ReadLatestStored());
        }
    }

    [Fact]
    public void FileDeletedLater_BecomesNull()
    {
        using var temp = new TempDirectory();
        string path = temp.File("preferences.json");
        File.WriteAllText(path, """{ "SchemaVersion": 2, "SourceCurrency": "EUR", "Favorites": ["USD"] }""");
        var service = Create(temp);
        Assert.NotNull(service.ReadLatestStored());

        File.Delete(path);

        Assert.Null(service.ReadLatestStored());
    }
}
