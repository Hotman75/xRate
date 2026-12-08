using xRate.Core.Hosting;
using xRate.Core.Services;
using xRate.Core.Settings;
using xRate.Core.Tests.Rates;
using xRate.Core.Tests.TestUtilities;

namespace xRate.Core.Tests.Hosting;

/// <summary>
/// <see cref="CoreServicesOptions.CreatePreferencesOnFirstEdit"/> (standalone extension): reading still creates nothing;
/// the first favorites or fee edit creates preferences.json from the initial preferences the service serves
/// (settings.json v1 read only, then the region); settings.json and the .bak files are never written; demo mode writes
/// nothing.
/// </summary>
[Collection(KnownCodesProviderCollection.Name)]
public sealed class CoreServicesFactoryPreferencesCreationTests : IDisposable
{
    private static readonly DateTimeOffset Now = new(2026, 12, 1, 10, 0, 0, TimeSpan.Zero);

    private readonly Func<string, bool>? _previousProvider = CurrencyService.KnownCodesProvider;
    private readonly TempDirectory _temp = new();
    private readonly List<CoreServices> _created = [];

    public void Dispose()
    {
        CurrencyService.KnownCodesProvider = _previousProvider;
        foreach (var services in _created) (services.Preferences as IDisposable)?.Dispose();
        _temp.Dispose();
    }

    private static CancellationToken Ct => TestContext.Current.CancellationToken;

    private string PreferencesPath => _temp.File("preferences.json");

    // Region-dependent initial favorites: the added code is one they do not hold yet.
    private static readonly string[] Candidates = ["NOK", "SEK", "DKK", "PLN"];

    private static string PickNew(AppPreferences shown) =>
        Candidates.First(c => c != shown.SourceCurrency && !shown.Favorites.Contains(c));

    private CoreServices Create(bool demo = false)
    {
        var services = CoreServicesFactory.Create(
            new CoreServicesOptions
            {
                DemoMode = demo,
                TimeProvider = new ManualTimeProvider(Now),
                BackUpCorruptPreferences = false,
                CreatePreferencesOnFirstEdit = true,
            },
            CoreServicesPaths.ForDataFolder(_temp.Path, demo),
            new FakeRateProvider(),
            new FakeHttpHandler().CreateClient(),
            isInternetAvailable: () => false);
        _created.Add(services);
        return services;
    }

    [Fact]
    public void Reads_CreateNoFile()
    {
        var services = Create();

        _ = services.Preferences.Current;
        _ = services.Preferences.ReadLatest();
        Assert.Null(services.Preferences.ReadLatestStored());

        Assert.Empty(Directory.EnumerateFileSystemEntries(_temp.Path, "*", SearchOption.AllDirectories));
    }

    [Fact]
    public async Task FirstFavoriteEdit_CreatesFile_WithTheFavoritesThePaletteShowed()
    {
        var services = Create();
        var shown = services.Preferences.ReadLatest();
        string added = PickNew(shown);

        Assert.Equal(SharedFavoriteEditResult.Added, await services.SharedFavorites.AddAsync(added, Ct));

        Assert.True(File.Exists(PreferencesPath));
        AppPreferences stored = services.Preferences.ReadLatestStored()!;
        Assert.NotNull(stored);
        Assert.Equal(shown.SourceCurrency, stored.SourceCurrency);
        Assert.Equal([.. shown.Favorites, added], stored.Favorites);
        Assert.False(stored.Onboarding.Completed);
        Assert.Equal(["preferences.json"], Directory.EnumerateFileSystemEntries(_temp.Path).Select(Path.GetFileName));
    }

    [Fact]
    public async Task FirstFeeEdit_CreatesFile()
    {
        var services = Create();

        Assert.Equal(SharedFeeEditResult.Saved, await services.SharedFees.SetAsync(FeePreset.Bank, 0, Ct));

        AppPreferences stored = services.Preferences.ReadLatestStored()!;
        Assert.NotNull(stored);
        Assert.True(stored.Fees.Enabled);
        Assert.Equal(FeePreset.Bank, stored.Fees.Preset);
    }

    [Fact]
    public async Task FirstCopySeparatorEdit_CreatesFile()
    {
        var services = Create();

        Assert.Equal(SharedCopyFormatEditResult.Saved, await services.SharedCopyFormat.SetDecimalSeparatorAsync(CopyDecimalSeparator.Comma, Ct));

        AppPreferences stored = services.Preferences.ReadLatestStored()!;
        Assert.NotNull(stored);
        Assert.Equal(CopyDecimalSeparator.Comma, stored.CopyDecimalSeparator);
    }

    [Fact]
    public async Task LegacySettings_SeedTheCreatedFile_AndAreNeverWritten()
    {
        string settingsPath = _temp.File("settings.json");
        const string legacy = """{"DefaultFrom":"GBP","DefaultTo":"JPY"}""";
        File.WriteAllText(settingsPath, legacy);
        DateTime legacyStamp = File.GetLastWriteTimeUtc(settingsPath);
        var services = Create();
        string added = PickNew(services.Preferences.ReadLatest());

        Assert.Equal(SharedFavoriteEditResult.Added, await services.SharedFavorites.AddAsync(added, Ct));

        AppPreferences stored = services.Preferences.ReadLatestStored()!;
        Assert.Equal("GBP", stored.SourceCurrency);
        Assert.Equal("JPY", stored.Favorites[0]);
        Assert.Equal(added, stored.Favorites[^1]);
        Assert.Equal(legacy, File.ReadAllText(settingsPath));
        Assert.Equal(legacyStamp, File.GetLastWriteTimeUtc(settingsPath));
        Assert.Empty(Directory.EnumerateFiles(_temp.Path, "*.bak"));
    }

    [Fact]
    public async Task DemoMode_StillWritesNothing()
    {
        var services = Create(demo: true);

        Assert.Equal(SharedFavoriteEditResult.Unavailable, await services.SharedFavorites.AddAsync("NOK", Ct));
        Assert.Equal(SharedFeeEditResult.Unavailable, await services.SharedFees.SetAsync(FeePreset.Bank, 0, Ct));
        Assert.Equal(SharedCopyFormatEditResult.Unavailable, await services.SharedCopyFormat.SetDecimalSeparatorAsync(CopyDecimalSeparator.Comma, Ct));

        Assert.Empty(Directory.EnumerateFileSystemEntries(_temp.Path, "*", SearchOption.AllDirectories));
    }
}
