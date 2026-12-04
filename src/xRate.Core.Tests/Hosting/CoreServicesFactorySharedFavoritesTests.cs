using xRate.Core.Hosting;
using xRate.Core.Services;
using xRate.Core.Settings;
using xRate.Core.Tests.Rates;
using xRate.Core.Tests.TestUtilities;

namespace xRate.Core.Tests.Hosting;

/// <summary>
/// <see cref="CoreServices.SharedFavorites"/>, preferences.json watching, and the invariant
/// "the factory on an empty folder creates no file" (the extension must never create preferences.json).
/// </summary>
[Collection(KnownCodesProviderCollection.Name)]
public sealed class CoreServicesFactorySharedFavoritesTests : IDisposable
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

    private CoreServices Create(bool demo = false)
    {
        var services = CoreServicesFactory.Create(
            new CoreServicesOptions { DemoMode = demo, TimeProvider = new ManualTimeProvider(Now) },
            CoreServicesPaths.ForDataFolder(_temp.Path, demo),
            new FakeRateProvider(),
            new FakeHttpHandler().CreateClient(),
            isInternetAvailable: () => false);
        _created.Add(services);
        return services;
    }

    [Fact]
    public async Task Create_OnEmptyFolder_CreatesNoFile()
    {
        var services = Create();

        _ = services.Preferences.Current;
        _ = services.Preferences.ReadLatest();
        Assert.Equal(SharedFavoriteEditResult.Unavailable, await services.SharedFavorites.AddAsync("USD", Ct));
        Assert.Equal(SharedFavoriteEditResult.Unavailable, await services.SharedFavorites.RemoveAsync("USD", Ct));

        Assert.Empty(Directory.EnumerateFileSystemEntries(_temp.Path, "*", SearchOption.AllDirectories));
    }

    [Fact]
    public void Create_DemoOnEmptyFolder_CreatesNoFile()
    {
        var services = Create(demo: true);

        _ = services.Preferences.Current;

        Assert.Empty(Directory.EnumerateFileSystemEntries(_temp.Path, "*", SearchOption.AllDirectories));
    }

    [Fact]
    public async Task Create_ExistingPreferences_SharedFavoritesEditsTheFile_AndPreferencesFollow()
    {
        File.WriteAllText(_temp.File("preferences.json"),
            """{ "SchemaVersion": 2, "SourceCurrency": "EUR", "Favorites": ["USD"], "SelectedFavorite": "USD" }""");
        var services = Create();
        Assert.Equal(["USD"], services.Preferences.Current.Favorites);
        Assert.True(((PreferencesService)services.Preferences).IsWatching);
        await Task.Delay(40, Ct); // modification date distinct from the test's write

        Assert.Equal(SharedFavoriteEditResult.Added, await services.SharedFavorites.AddAsync("GBP", Ct));

        Assert.Equal(["USD", "GBP"], services.Preferences.ReadLatest().Favorites);
    }

    [Fact]
    public async Task Create_DemoMode_SharedFavoritesUnavailable_NothingWritten()
    {
        string realPreferences = _temp.File("preferences.json");
        const string content = """{ "SchemaVersion": 2, "SourceCurrency": "EUR", "Favorites": ["USD"] }""";
        File.WriteAllText(realPreferences, content);
        var services = Create(demo: true);
        var before = services.Preferences.Current.Favorites.ToArray();

        Assert.Equal(SharedFavoriteEditResult.Unavailable, await services.SharedFavorites.AddAsync("NOK", Ct));
        Assert.Equal(SharedFavoriteEditResult.Unavailable, await services.SharedFavorites.RemoveAsync("USD", Ct));

        Assert.Equal(content, File.ReadAllText(realPreferences));
        Assert.False(Directory.Exists(Path.Combine(_temp.Path, CoreServicesPaths.DemoFolderName)));
        Assert.Equal(before, services.Preferences.Current.Favorites);
    }
}
