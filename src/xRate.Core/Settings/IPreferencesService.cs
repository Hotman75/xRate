namespace xRate.Core.Settings;

/// <summary>Loads and saves preferences.json (atomic writes, migration from v1).</summary>
public interface IPreferencesService
{
    /// <summary>Current preferences (defaults when the file is missing or invalid).</summary>
    AppPreferences Current { get; }

    /// <summary>Replaces <see cref="Current"/> with <paramref name="p"/> and writes it to disk.</summary>
    Task SaveAsync(AppPreferences p, CancellationToken ct = default);

    /// <summary>Raised after <see cref="Current"/> changed.</summary>
    event EventHandler? Changed;

    /// <summary>
    /// Same as <see cref="Current"/>, but checks the file right now, without the throttling of <see cref="Current"/>,
    /// so that a write by the other process (Command Palette extension) is never missed. Use it before a
    /// read-modify-write of the preferences. Default: <see cref="Current"/> (services without a shared file).
    /// </summary>
    AppPreferences ReadLatest() => Current;

    /// <summary>
    /// <see cref="ReadLatest"/> when the preferences are the user's saved ones; null when the shared file is missing or
    /// invalid and <see cref="Current"/> only holds initial preferences built in memory. Default: <see cref="ReadLatest"/>
    /// (services without a shared file, demo: their preferences are authoritative).
    /// </summary>
    AppPreferences? ReadLatestStored() => ReadLatest();

    /// <summary>
    /// Cross-process lock of the shared file, to hold around a read-modify-write cycle
    /// (<see cref="ReadLatest"/>, then <see cref="SaveAsync"/>) so that the other process (Command Palette extension)
    /// never edits the file in between. Null when the service has no shared file (default) or the lock could not be
    /// acquired in time: proceed anyway. Not reentrant. Dispose the result to release it.
    /// </summary>
    Task<IDisposable?> AcquireEditLockAsync(CancellationToken ct = default) => Task.FromResult<IDisposable?>(null);
}
