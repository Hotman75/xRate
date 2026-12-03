using xRate.Core.Hosting;
using xRate.Core.Services;
using xRate.Core.Settings;
using xRate.Core.Tests.Hosting;
using xRate.Core.Tests.Rates;
using xRate.Core.Tests.TestUtilities;

namespace xRate.Core.Tests.Upgrade;

/// <summary>
/// Phase 10.4 : mise à niveau de bout en bout, dossier de données v1 (fixtures T0.3 copiées en dossier temporaire)
/// → <see cref="CoreServicesFactory"/>. Les fichiers v1 ne sont jamais modifiés (contrôle à l'octet et à la date).
/// </summary>
[Collection(KnownCodesProviderCollection.Name)]
public sealed class V1FolderUpgradeTests : IDisposable
{
    private static readonly DateTimeOffset Now = new(2026, 11, 30, 10, 0, 0, TimeSpan.Zero);

    private readonly Func<string, bool>? _previousProvider = CurrencyService.KnownCodesProvider;
    private readonly TempDirectory _temp = new();

    public void Dispose()
    {
        CurrencyService.KnownCodesProvider = _previousProvider;
        _temp.Dispose();
    }

    private CoreServicesPaths Paths => CoreServicesPaths.ForDataFolder(_temp.Path, demoMode: false);

    private CoreServices CreateOffline() =>
        CoreServicesFactory.Create(
            new CoreServicesOptions { TimeProvider = new ManualTimeProvider(Now) },
            Paths,
            new FakeRateProvider(),
            new FakeHttpHandler().CreateClient(),
            isInternetAvailable: () => false);

    [Fact]
    public async Task FullV1Folder_PreferencesTakeV1Pair_V1FilesUnchangedToTheByte()
    {
        var paths = Paths;
        V1Fixtures.CopyTo(V1Fixtures.Settings, paths.LegacySettings);
        V1Fixtures.CopyTo(V1Fixtures.RatesV12, paths.RatesCache);
        var settingsStamp = File.GetLastWriteTimeUtc(paths.LegacySettings);
        var cacheStamp = File.GetLastWriteTimeUtc(paths.RatesCache);

        var services = CreateOffline();
        var prefs = services.Preferences.Current;

        Assert.Equal("GBP", prefs.SourceCurrency);
        Assert.Equal("JPY", prefs.Favorites[0]);
        Assert.Equal(AppPreferences.CurrentSchemaVersion, prefs.SchemaVersion);

        // v1 cache read as is: rates, publication date, implicit Frankfurter source.
        Assert.Equal(1.0968, services.Rates.GetCachedRates("EUR", ["USD"])["USD"], 4);
        Assert.Equal(new DateOnly(2026, 11, 30), services.Rates.RatesDate);
        Assert.Equal(Core.Rates.RateSourceNames.Frankfurter, services.Rates.RatesSource);

        // First save by the app: preferences.json is created with the v1 pair.
        await services.Preferences.SaveAsync(prefs, TestContext.Current.CancellationToken);
        string written = File.ReadAllText(paths.Preferences);
        Assert.Contains("\"SourceCurrency\": \"GBP\"", written);
        Assert.Contains("\"JPY\"", written);

        Assert.Equal(V1Fixtures.Bytes(V1Fixtures.Settings), File.ReadAllBytes(paths.LegacySettings));
        Assert.Equal(V1Fixtures.Bytes(V1Fixtures.RatesV12), File.ReadAllBytes(paths.RatesCache));
        Assert.Equal(settingsStamp, File.GetLastWriteTimeUtc(paths.LegacySettings));
        Assert.Equal(cacheStamp, File.GetLastWriteTimeUtc(paths.RatesCache));
    }

    [Fact]
    public void FullV1Folder_SecondLaunch_ReusesPreferencesAndIgnoresLaterV1Changes()
    {
        var paths = Paths;
        V1Fixtures.CopyTo(V1Fixtures.Settings, paths.LegacySettings);
        File.WriteAllText(paths.Preferences, """{ "SchemaVersion": 2, "SourceCurrency": "CAD", "Favorites": ["USD"] }""");

        var services = CreateOffline();

        Assert.Equal("CAD", services.Preferences.Current.SourceCurrency);
        Assert.Equal(["USD"], services.Preferences.Current.Favorites);
        Assert.Equal(V1Fixtures.Bytes(V1Fixtures.Settings), File.ReadAllBytes(paths.LegacySettings));
    }

    [Fact]
    public void CacheOnly_UsesRegionalDefaults_ReadsCache_CreatesNoSettings()
    {
        var paths = Paths;
        V1Fixtures.CopyTo(V1Fixtures.RatesLegacyExt, paths.RatesCache);
        var expected = PreferencesMigrator.FromLegacy(null, WindowsRegion.Current());

        var services = CreateOffline();

        Assert.Equal(expected.SourceCurrency, services.Preferences.Current.SourceCurrency);
        Assert.Equal(expected.Favorites, services.Preferences.Current.Favorites);
        Assert.Equal(1.0968, services.Rates.GetCachedRates("EUR", ["USD"])["USD"], 4);
        Assert.False(File.Exists(paths.LegacySettings));
        Assert.Equal(V1Fixtures.Bytes(V1Fixtures.RatesLegacyExt), File.ReadAllBytes(paths.RatesCache));
    }

    [Fact]
    public async Task NewerSchemaPreferences_LoadedAsIs_NeverRewrittenNorMigratedFromV1()
    {
        var paths = Paths;
        V1Fixtures.CopyTo(V1Fixtures.Settings, paths.LegacySettings);
        int newer = AppPreferences.CurrentSchemaVersion + 1;
        string newerJson = $$"""{ "SchemaVersion": {{newer}}, "SourceCurrency": "CAD", "Favorites": ["USD", "CHF"], "FutureField": { "x": 1 } }""";
        File.WriteAllText(paths.Preferences, newerJson);
        byte[] before = File.ReadAllBytes(paths.Preferences);

        var services = CreateOffline();
        var prefs = services.Preferences.Current;

        Assert.Equal(newer, prefs.SchemaVersion);
        Assert.Equal("CAD", prefs.SourceCurrency);
        Assert.Equal(["USD", "CHF"], prefs.Favorites);
        Assert.False(PreferencesMigrator.Upgrade(prefs));
        // The extension's targeted edit refuses a newer schema: the file is left as is.
        Assert.Equal(SharedFavoriteEditResult.Unavailable,
            await services.SharedFavorites.AddAsync("JPY", TestContext.Current.CancellationToken));
        Assert.Equal(before, File.ReadAllBytes(paths.Preferences));
        Assert.Equal(V1Fixtures.Bytes(V1Fixtures.Settings), File.ReadAllBytes(paths.LegacySettings));
    }
}
