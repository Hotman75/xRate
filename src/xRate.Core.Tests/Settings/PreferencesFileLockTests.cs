using xRate.Core.Alerts;
using xRate.Core.Settings;
using xRate.Core.Tests.TestUtilities;

namespace xRate.Core.Tests.Settings;

/// <summary>
/// Cross-process lock of preferences.json (<see cref="PreferencesFileLock"/>) around the
/// read-modify-write cycles of the app (<see cref="PreferencesService.AcquireEditLockAsync"/>) and of the extension's targeted
/// editors, with non-blocking fallback. Unique mutex name per test (no interference with the installed app).
/// </summary>
public sealed class PreferencesFileLockTests : IDisposable
{
    private static readonly TimeSpan Long = TimeSpan.FromSeconds(10);
    private static readonly TimeSpan Short = TimeSpan.FromMilliseconds(150);

    private readonly TempDirectory _temp = new();

    public void Dispose() => _temp.Dispose();

    private string PreferencesPath => _temp.File("preferences.json");

    private static CancellationToken Ct => TestContext.Current.CancellationToken;

    private static string UniqueLockName() => $@"Local\xRate.Tests.Preferences.{Guid.NewGuid():N}";

    private void WritePreferences() =>
        File.WriteAllText(PreferencesPath, """
            {
              "SchemaVersion": 2,
              "SourceCurrency": "EUR",
              "Favorites": ["USD", "GBP"],
              "Theme": "Dark"
            }
            """);

    [Fact]
    public void DefaultLockName_IsSharedLocalNamespace()
    {
        // Same Local\ namespace as the history cache (app and extension: full-trust packages of the same session).
        Assert.Equal(@"Local\xRate.Preferences", PreferencesFileLock.DefaultLockName);
    }

    [Fact]
    public async Task TryAcquire_ReturnsNull_WhenHeldElsewhere_ThenSucceedsOnceReleased()
    {
        string name = UniqueLockName();
        IDisposable held = await NamedMutexLock.AcquireAsync(name, Long, Ct);

        Assert.Null(await PreferencesFileLock.TryAcquireAsync(name, Short, Ct));

        held.Dispose();
        using IDisposable? acquired = await PreferencesFileLock.TryAcquireAsync(name, Long, Ct);
        Assert.NotNull(acquired);
    }

    [Fact]
    public async Task PreferencesService_EditLock_HoldsTheNamedMutex()
    {
        string name = UniqueLockName();
        var service = new PreferencesService(PreferencesPath, _temp.File("settings.json"), TimeProvider.System,
            editLockName: name, editLockTimeout: Long);

        IDisposable? editLock = await service.AcquireEditLockAsync(Ct);
        Assert.NotNull(editLock);
        await Assert.ThrowsAsync<TimeoutException>(() => NamedMutexLock.AcquireAsync(name, Short, Ct));

        editLock!.Dispose();
        using IDisposable other = await NamedMutexLock.AcquireAsync(name, Long, Ct);
    }

    [Fact]
    public async Task NamedMutexLock_Timeout_MessageNamesTheLock_NotTheAlerts()
    {
        // The same lock serves the alerts, the history and the preferences.
        string name = UniqueLockName();
        using IDisposable held = await NamedMutexLock.AcquireAsync(name, Long, Ct);

        TimeoutException ex = await Assert.ThrowsAsync<TimeoutException>(() => NamedMutexLock.AcquireAsync(name, Short, Ct));

        Assert.Contains(name, ex.Message, StringComparison.Ordinal);
        Assert.DoesNotContain("alert", ex.Message, StringComparison.OrdinalIgnoreCase);
    }

    [Fact]
    public async Task PreferencesService_EditLock_FallsBackToNull_WhenNotAcquiredInTime()
    {
        string name = UniqueLockName();
        using IDisposable held = await NamedMutexLock.AcquireAsync(name, Long, Ct);
        var service = new PreferencesService(PreferencesPath, _temp.File("settings.json"), TimeProvider.System,
            editLockName: name, editLockTimeout: Short);

        Assert.Null(await service.AcquireEditLockAsync(Ct));
    }

    [Fact]
    public async Task FavoritesEditor_WaitsForTheAppWrite_ThenEdits()
    {
        WritePreferences();
        string name = UniqueLockName();
        IDisposable appWrite = await NamedMutexLock.AcquireAsync(name, Long, Ct);
        var editor = new SharedFavoritesEditor(PreferencesPath, name, Long);

        Task<SharedFavoriteEditResult> edit = editor.RemoveAsync("USD", Ct);
        await Task.Delay(300, Ct);
        Assert.False(edit.IsCompleted);
        Assert.Contains("\"USD\"", File.ReadAllText(PreferencesPath));

        appWrite.Dispose();
        Assert.Equal(SharedFavoriteEditResult.Removed, await edit.WaitAsync(Long, Ct));
        Assert.DoesNotContain("\"USD\"", File.ReadAllText(PreferencesPath));
    }

    [Fact]
    public async Task FavoritesEditor_ProceedsWithoutTheLock_WhenNotAcquiredInTime()
    {
        WritePreferences();
        string name = UniqueLockName();
        using IDisposable hung = await NamedMutexLock.AcquireAsync(name, Long, Ct);
        var editor = new SharedFavoritesEditor(PreferencesPath, name, Short);

        Assert.Equal(SharedFavoriteEditResult.Removed, await editor.RemoveAsync("USD", Ct).WaitAsync(Long, Ct));
    }

    [Fact]
    public async Task FeeEditor_WaitsForTheAppWrite_ThenEdits()
    {
        WritePreferences();
        string name = UniqueLockName();
        IDisposable appWrite = await NamedMutexLock.AcquireAsync(name, Long, Ct);
        var editor = new SharedFeeEditor(PreferencesPath, name, Long);

        Task<SharedFeeEditResult> edit = editor.SetAsync(FeePreset.Bank, 0, Ct);
        await Task.Delay(300, Ct);
        Assert.False(edit.IsCompleted);
        Assert.DoesNotContain("\"Fees\"", File.ReadAllText(PreferencesPath));

        appWrite.Dispose();
        Assert.Equal(SharedFeeEditResult.Saved, await edit.WaitAsync(Long, Ct));
        Assert.Contains("\"Fees\"", File.ReadAllText(PreferencesPath));
    }

    [Fact]
    public async Task FeeEditor_ProceedsWithoutTheLock_WhenNotAcquiredInTime()
    {
        WritePreferences();
        string name = UniqueLockName();
        using IDisposable hung = await NamedMutexLock.AcquireAsync(name, Long, Ct);
        var editor = new SharedFeeEditor(PreferencesPath, name, Short);

        Assert.Equal(SharedFeeEditResult.Saved, await editor.SetAsync(FeePreset.Bank, 0, Ct).WaitAsync(Long, Ct));
    }
}
