using System.Globalization;
using xRate.Core.Settings;
using xRate.Core.Tests.TestUtilities;

namespace xRate.Core.Tests.Settings;

/// <summary>
/// The standalone Command Palette extension creates preferences.json on its first favorites or fee edit, before the
/// app was ever launched. The app's first launch adopts that file as stored preferences (favorites, fee, source),
/// never rebuilds it from settings.json v1 or the region, never backs it up as corrupt, and still offers its welcome.
/// settings.json v1 is read only: its pair is what the extension seeded the file with. Always on a temporary folder.
/// </summary>
public sealed class ExtensionCreatedPreferencesAdoptionTests : IDisposable
{
    // Unique per test class: never contends with the real app or the other editor tests.
    private static readonly string LockName = @"Local\xRate.Tests.Adoption." + Guid.NewGuid().ToString("N");
    private static readonly TimeSpan LockTimeout = TimeSpan.FromSeconds(2);
    private static readonly DateTimeOffset Start = new(2026, 12, 5, 12, 0, 0, TimeSpan.Zero);
    private static readonly RegionInfo Region = new("FR");

    private readonly TempDirectory _temp = new();

    public void Dispose() => _temp.Dispose();

    private string PreferencesPath => _temp.File("preferences.json");

    private string SettingsPath => _temp.File("settings.json");

    private static CancellationToken Ct => TestContext.Current.CancellationToken;

    /// <summary>The extension's own service (never backs up a corrupt file), source of the initial preferences.</summary>
    private PreferencesService ExtensionService() =>
        new(PreferencesPath, SettingsPath, new ManualTimeProvider(Start), Region, backUpCorruptFile: false, editLockName: LockName);

    /// <summary>The app's service on its first launch.</summary>
    private PreferencesService AppService() =>
        new(PreferencesPath, SettingsPath, new ManualTimeProvider(Start), Region, editLockName: LockName);

    private async Task<AppPreferences> CreateFileFromTheExtensionAsync(string addedFavorite, FeePreset fee)
    {
        var extension = ExtensionService();
        var favorites = new SharedFavoritesEditor(PreferencesPath, LockName, LockTimeout, extension.BuildInitialPreferences);
        var fees = new SharedFeeEditor(PreferencesPath, LockName, LockTimeout, extension.BuildInitialPreferences);

        AppPreferences initial = extension.BuildInitialPreferences();
        Assert.Equal(SharedFavoriteEditResult.Added, await favorites.AddAsync(addedFavorite, Ct));
        Assert.Equal(SharedFeeEditResult.Saved, await fees.SetAsync(fee, 0, Ct));
        Assert.True(File.Exists(PreferencesPath));
        return initial;
    }

    [Fact]
    public async Task FirstLaunch_AdoptsTheFavoritesAndTheFee()
    {
        AppPreferences initial = await CreateFileFromTheExtensionAsync("JPY", FeePreset.Bank);

        var app = AppService();

        Assert.NotNull(app.ReadLatestStored()); // stored preferences, not the in-memory initial ones
        AppPreferences current = app.Current;
        Assert.Equal(initial.SourceCurrency, current.SourceCurrency);
        Assert.Equal([.. initial.Favorites, "JPY"], current.Favorites);
        Assert.True(current.Fees.Enabled);
        Assert.Equal(2.5, current.Fees.Percent);
        Assert.Equal(FeePreset.Bank, current.Fees.Preset);
        // The welcome is still offered (Onboarding.Completed false), and nothing else is written.
        Assert.False(current.Onboarding.Completed);
        Assert.False(File.Exists(PreferencesPath + PreferencesService.BackupSuffix));
        Assert.False(File.Exists(SettingsPath));
    }

    [Fact]
    public async Task FirstLaunch_WithSettingsV1_SeededFromV1_ThenAdoptedWithoutRemigrating()
    {
        const string v1 = """{"DefaultFrom":"GBP","DefaultTo":"CHF"}""";
        File.WriteAllText(SettingsPath, v1);

        await CreateFileFromTheExtensionAsync("JPY", FeePreset.Visa);

        // The extension seeded the file with the v1 pair (same initial preferences as the app would build).
        var app = AppService();
        AppPreferences current = app.Current;
        Assert.Equal("GBP", current.SourceCurrency);
        Assert.Equal("CHF", current.Favorites[0]);
        Assert.Contains("JPY", current.Favorites);
        Assert.Equal(FeePreset.Visa, current.Fees.Preset);

        // The old extension rewrites settings.json afterwards: preferences.json exists, so it is not migrated again.
        File.WriteAllText(SettingsPath, """{"DefaultFrom":"USD","DefaultTo":"CAD"}""");
        var relaunched = AppService();
        Assert.Equal("GBP", relaunched.Current.SourceCurrency);
        Assert.DoesNotContain("CAD", relaunched.Current.Favorites);
        Assert.Contains("JPY", relaunched.Current.Favorites);

        // settings.json v1 is never touched by the app.
        Assert.Equal("""{"DefaultFrom":"USD","DefaultTo":"CAD"}""", File.ReadAllText(SettingsPath));
    }

    [Fact]
    public async Task WelcomeWrite_OnTheAdoptedFile_KeepsTheExtensionEdits()
    {
        await CreateFileFromTheExtensionAsync("JPY", FeePreset.Bank);
        var app = AppService();

        // What the welcome's "Skip" does through PreferencesUpdater: re-read, mutate, save.
        AppPreferences latest = app.ReadLatest();
        latest.Onboarding.Completed = true;
        await app.SaveAsync(latest, Ct);

        var relaunched = AppService();
        Assert.True(relaunched.Current.Onboarding.Completed);
        Assert.Contains("JPY", relaunched.Current.Favorites);
        Assert.Equal(FeePreset.Bank, relaunched.Current.Fees.Preset);
    }

    [Fact]
    public void WithoutTheExtensionFile_V1MigrationIsUnchanged()
    {
        File.WriteAllText(SettingsPath, """{"DefaultFrom":"GBP","DefaultTo":"CHF"}""");

        var app = AppService();

        Assert.Null(app.ReadLatestStored()); // nothing stored yet: initial preferences in memory
        Assert.Equal("GBP", app.Current.SourceCurrency);
        Assert.Equal("CHF", app.Current.Favorites[0]);
        Assert.False(File.Exists(PreferencesPath));
    }
}
