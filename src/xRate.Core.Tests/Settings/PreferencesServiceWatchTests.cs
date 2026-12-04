using System.Globalization;
using xRate.Core.Settings;
using xRate.Core.Tests.TestUtilities;

namespace xRate.Core.Tests.Settings;

/// <summary>
/// Écritures externes de preferences.json (phase 7, T5b) : surveillance du fichier, relecture forcée
/// (<see cref="PreferencesService.ReadLatest"/>), écritures propres ignorées. Dossiers temporaires uniquement.
/// </summary>
public sealed class PreferencesServiceWatchTests : IDisposable
{
    private static readonly DateTimeOffset Start = new(2026, 12, 1, 12, 0, 0, TimeSpan.Zero);
    private static readonly TimeSpan Debounce = TimeSpan.FromMilliseconds(50);
    private static readonly TimeSpan EventTimeout = TimeSpan.FromSeconds(10);

    private readonly TempDirectory _temp = new();
    private readonly List<PreferencesService> _services = [];

    public void Dispose()
    {
        foreach (var service in _services) service.Dispose();
        _temp.Dispose();
    }

    private static CancellationToken Ct => TestContext.Current.CancellationToken;

    private string PreferencesPath => _temp.File("preferences.json");

    private PreferencesService Create(ManualTimeProvider? clock = null, string? path = null)
    {
        var service = new PreferencesService(path ?? PreferencesPath, _temp.File("settings.json"),
            clock ?? new ManualTimeProvider(Start), new RegionInfo("FR"));
        _services.Add(service);
        return service;
    }

    private async Task<PreferencesService> CreateWithFileAsync(ManualTimeProvider? clock = null)
    {
        var service = Create(clock);
        await service.SaveAsync(new AppPreferences { SourceCurrency = "EUR", Favorites = ["USD"], SelectedFavorite = "USD" }, Ct);
        // Écritures distinguées par leur date de modification : l'écriture « externe » doit tomber sur un autre tic d'horloge.
        await Task.Delay(40, Ct);
        return service;
    }

    private static TaskCompletionSource ObserveChanged(PreferencesService service, Func<bool>? when = null)
    {
        var raised = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        service.Changed += (_, _) =>
        {
            if (when is null || when()) raised.TrySetResult();
        };
        return raised;
    }

    [Fact]
    public async Task ExternalWrite_IsReloaded_AndRaisesChanged()
    {
        var service = await CreateWithFileAsync();
        Assert.True(service.StartWatching(Debounce));
        var changed = ObserveChanged(service, () => service.Current.Favorites.Contains("JPY"));

        Assert.Equal(SharedFavoriteEditResult.Added, await new SharedFavoritesEditor(PreferencesPath).AddAsync("JPY", Ct));

        await changed.Task.WaitAsync(EventTimeout, Ct);
        Assert.Equal(["USD", "JPY"], service.Current.Favorites);
    }

    [Fact]
    public async Task OwnWrite_RaisesChangedOnce_WatcherIgnoresIt()
    {
        var service = await CreateWithFileAsync();
        Assert.True(service.StartWatching(Debounce));
        int count = 0;
        service.Changed += (_, _) => Interlocked.Increment(ref count);

        await service.SaveAsync(new AppPreferences { SourceCurrency = "EUR", Favorites = ["USD", "GBP"] }, Ct);
        await Task.Delay(Debounce * 10, Ct); // laisse passer l'anti-rebond de la surveillance

        Assert.Equal(1, Volatile.Read(ref count)); // celui de SaveAsync, aucun de la surveillance
    }

    [Fact]
    public async Task ReadLatest_SeesExternalWrite_WithinThrottleInterval()
    {
        var clock = new ManualTimeProvider(Start);
        var service = await CreateWithFileAsync(clock);
        _ = service.Current;
        int changed = 0;
        service.Changed += (_, _) => changed++;

        Assert.Equal(SharedFavoriteEditResult.Added, await new SharedFavoritesEditor(PreferencesPath).AddAsync("CHF", Ct));

        // Même instant : Current ne revérifie pas encore le fichier (au plus une fois par seconde)…
        Assert.Equal(["USD"], service.Current.Favorites);
        // … ReadLatest, si.
        Assert.Equal(["USD", "CHF"], service.ReadLatest().Favorites);
        Assert.Equal(1, changed);
        Assert.Equal(["USD", "CHF"], service.Current.Favorites);
    }

    [Fact]
    public async Task ReadLatest_NoExternalWrite_RaisesNothing()
    {
        var service = await CreateWithFileAsync();
        int changed = 0;
        service.Changed += (_, _) => changed++;

        _ = service.ReadLatest();
        _ = service.ReadLatest();

        Assert.Equal(0, changed);
    }

    [Fact]
    public void StartWatching_MissingFolder_ReturnsFalse_AndCreatesNothing()
    {
        string folder = _temp.File("missing");
        var service = Create(path: Path.Combine(folder, "preferences.json"));

        Assert.False(service.StartWatching(Debounce));
        Assert.False(service.IsWatching);
        Assert.False(Directory.Exists(folder));
    }

    [Fact]
    public void StartWatching_MissingFile_CreatesNothing()
    {
        var service = Create();
        _ = service.Current;

        Assert.True(service.StartWatching(Debounce));
        Assert.True(service.StartWatching(Debounce)); // idempotent
        Assert.Empty(Directory.EnumerateFileSystemEntries(_temp.Path));
    }

    [Fact]
    public async Task FileCreatedLater_ByTheApp_IsWatched()
    {
        // Fichier absent au démarrage (extension avant le premier lancement de l'app), créé ensuite par l'app.
        var extension = Create();
        _ = extension.Current;
        Assert.True(extension.StartWatching(Debounce));
        var changed = ObserveChanged(extension, () => extension.Current.SourceCurrency == "GBP");

        var app = Create(path: PreferencesPath);
        await app.SaveAsync(new AppPreferences { SourceCurrency = "GBP", Favorites = ["USD"] }, Ct);

        await changed.Task.WaitAsync(EventTimeout, Ct);
        Assert.Equal("GBP", extension.Current.SourceCurrency);
    }

    [Fact]
    public async Task Dispose_StopsWatching_ServiceStillUsable()
    {
        var service = await CreateWithFileAsync();
        Assert.True(service.StartWatching(Debounce));
        service.Dispose();
        int changed = 0;
        service.Changed += (_, _) => Interlocked.Increment(ref changed);

        await new SharedFavoritesEditor(PreferencesPath).AddAsync("JPY", Ct);
        await Task.Delay(Debounce * 10, Ct);

        Assert.False(service.IsWatching);
        Assert.Equal(0, Volatile.Read(ref changed));
        Assert.Equal(["USD", "JPY"], service.ReadLatest().Favorites);
        Assert.Throws<ObjectDisposedException>(() => service.StartWatching(Debounce));
    }
}
