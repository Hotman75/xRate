using xRate.Core.Settings;
using xRate.Core.Tests.TestUtilities;
using xRate.Presentation.Preferences;

namespace xRate.Presentation.Tests.Preferences;

/// <summary>
/// Revue phase 11 : l'écriture regroupée tient le verrou inter-process de preferences.json
/// (<see cref="IPreferencesService.AcquireEditLockAsync"/>) autour de la relecture et de l'écriture, et écrit quand même
/// quand il n'est pas obtenu (repli non bloquant).
/// </summary>
public class PreferencesUpdaterLockTests
{
    private static readonly DateTimeOffset Start = new(2026, 12, 3, 12, 0, 0, TimeSpan.Zero);

    private static CancellationToken Ct => TestContext.Current.CancellationToken;

    [Fact]
    public async Task Write_HoldsTheEditLock_AroundReadAndSave()
    {
        var prefs = new JournalPreferences(grantLock: true);
        var updater = new PreferencesUpdater(prefs, new ManualTimeProvider(Start), TimeSpan.Zero);

        await updater.UpdateAsync(p => p.LastAmountText = "7", Ct);

        Assert.Equal(["lock", "read", "save", "unlock"], prefs.Journal);
        Assert.Equal("7", prefs.Current.LastAmountText);
    }

    [Fact]
    public async Task Write_ProceedsWithoutTheLock_WhenNotAcquired()
    {
        var prefs = new JournalPreferences(grantLock: false);
        var updater = new PreferencesUpdater(prefs, new ManualTimeProvider(Start), TimeSpan.Zero);

        await updater.UpdateAsync(p => p.LastAmountText = "8", Ct);

        Assert.Equal(["lock?", "read", "save"], prefs.Journal);
        Assert.Equal("8", prefs.Current.LastAmountText);
    }

    /// <summary>Préférences en mémoire qui journalisent verrou, relecture et écriture.</summary>
    private sealed class JournalPreferences(bool grantLock) : IPreferencesService
    {
        private readonly object _gate = new();

        public List<string> Journal { get; } = [];

        public AppPreferences Current { get; private set; } = new();

        public event EventHandler? Changed;

        public AppPreferences ReadLatest()
        {
            Log("read");
            return Current;
        }

        public Task SaveAsync(AppPreferences p, CancellationToken ct = default)
        {
            Log("save");
            Current = p;
            Changed?.Invoke(this, EventArgs.Empty);
            return Task.CompletedTask;
        }

        public Task<IDisposable?> AcquireEditLockAsync(CancellationToken ct = default)
        {
            if (!grantLock)
            {
                Log("lock?");
                return Task.FromResult<IDisposable?>(null);
            }

            Log("lock");
            return Task.FromResult<IDisposable?>(new Releaser(this));
        }

        private void Log(string entry)
        {
            lock (_gate) Journal.Add(entry);
        }

        private sealed class Releaser(JournalPreferences owner) : IDisposable
        {
            public void Dispose() => owner.Log("unlock");
        }
    }
}
