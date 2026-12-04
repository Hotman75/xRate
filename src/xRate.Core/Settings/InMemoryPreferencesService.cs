namespace xRate.Core.Settings;

/// <summary>
/// Preferences kept in memory only (demo mode): <see cref="SaveAsync"/> replaces <see cref="Current"/> and never
/// writes a file, so a demo session cannot modify preferences.json and always starts from the same seed.
/// Thread-safe; <see cref="Changed"/> is raised outside the lock, on the saving thread.
/// </summary>
internal sealed class InMemoryPreferencesService : IPreferencesService
{
    private readonly object _gate = new();
    private AppPreferences _current;

    public InMemoryPreferencesService(AppPreferences initial)
    {
        ArgumentNullException.ThrowIfNull(initial);
        _current = PreferencesSanitizer.Sanitize(initial);
    }

    public event EventHandler? Changed;

    public AppPreferences Current
    {
        get { lock (_gate) return _current; }
    }

    public Task SaveAsync(AppPreferences p, CancellationToken ct = default)
    {
        ArgumentNullException.ThrowIfNull(p);
        ct.ThrowIfCancellationRequested();
        lock (_gate) _current = p;
        Changed?.Invoke(this, EventArgs.Empty);
        return Task.CompletedTask;
    }
}
