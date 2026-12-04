using xRate.Core.Settings;

namespace xRate.Presentation.Tests.Fakes;

/// <summary>In-memory preferences: SaveAsync replaces Current, counts the writes and raises Changed.</summary>
internal sealed class FakePreferencesService : IPreferencesService
{
    public FakePreferencesService(AppPreferences? initial = null) => Current = initial ?? new AppPreferences();

    public AppPreferences Current { get; private set; }

    public event EventHandler? Changed;

    public int SaveCount { get; private set; }

    public List<AppPreferences> Saved { get; } = [];

    /// <summary>
    /// If not null, SaveAsync waits for this task before writing ("in progress" write, file not yet up to date).
    /// </summary>
    public Task? SaveGate { get; set; }

    /// <summary>Completed when a SaveAsync is waiting on <see cref="SaveGate"/>.</summary>
    public TaskCompletionSource SaveStarted { get; } = new(TaskCreationOptions.RunContinuationsAsynchronously);

    public async Task SaveAsync(AppPreferences p, CancellationToken ct = default)
    {
        ArgumentNullException.ThrowIfNull(p);
        if (SaveGate is { } gate)
        {
            SaveStarted.TrySetResult();
            await gate.ConfigureAwait(false);
        }
        if (SaveFailure is { } failure) throw failure;
        SaveCount++;
        Saved.Add(p);
        Current = p;
        if (RaiseChangedOnSave) Changed?.Invoke(this, EventArgs.Empty);
    }

    /// <summary>Exception thrown by SaveAsync (file locked...); null = success.</summary>
    public Exception? SaveFailure { get; set; }

    /// <summary>False: SaveAsync does not raise Changed (service that ignores its own writes).</summary>
    public bool RaiseChangedOnSave { get; set; } = true;

    /// <summary>Simulates an external modification not yet signaled (Changed not raised).</summary>
    public void ReplaceSilently(AppPreferences p) => Current = p;

    /// <summary>
    /// Simulates an extension write on disk that <see cref="Current"/> has not seen yet (reread limited
    /// to once per second): only <see cref="ReadLatest"/> loads it, and then raises Changed.
    /// </summary>
    public void WriteOnDiskUnnoticed(AppPreferences p) => _onDisk = p;

    private AppPreferences? _onDisk;

    /// <summary>Number of calls to <see cref="ReadLatest"/>.</summary>
    public int ReadLatestCount { get; private set; }

    /// <summary>Like PreferencesService: loads an external write not yet seen, then raises Changed.</summary>
    public AppPreferences ReadLatest()
    {
        ReadLatestCount++;
        if (_onDisk is { } disk)
        {
            _onDisk = null;
            Current = disk;
            Changed?.Invoke(this, EventArgs.Empty);
        }
        return Current;
    }

    /// <summary>Simulates an external modification (other process): replaces Current and raises Changed.</summary>
    public void ReplaceExternally(AppPreferences p)
    {
        Current = p;
        Changed?.Invoke(this, EventArgs.Empty);
    }
}
