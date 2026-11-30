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
}
