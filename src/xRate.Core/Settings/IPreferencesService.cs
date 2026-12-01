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
}
