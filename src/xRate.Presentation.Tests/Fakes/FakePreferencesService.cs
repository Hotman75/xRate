using xRate.Core.Settings;

namespace xRate.Presentation.Tests.Fakes;

/// <summary>Préférences en mémoire : SaveAsync remplace Current, compte les écritures et lève Changed.</summary>
internal sealed class FakePreferencesService : IPreferencesService
{
    public FakePreferencesService(AppPreferences? initial = null) => Current = initial ?? new AppPreferences();

    public AppPreferences Current { get; private set; }

    public event EventHandler? Changed;

    public int SaveCount { get; private set; }

    public List<AppPreferences> Saved { get; } = [];

    public Task SaveAsync(AppPreferences p, CancellationToken ct = default)
    {
        ArgumentNullException.ThrowIfNull(p);
        SaveCount++;
        Saved.Add(p);
        Current = p;
        Changed?.Invoke(this, EventArgs.Empty);
        return Task.CompletedTask;
    }

    /// <summary>Simule une modification externe (autre process) : remplace Current et lève Changed.</summary>
    public void ReplaceExternally(AppPreferences p)
    {
        Current = p;
        Changed?.Invoke(this, EventArgs.Empty);
    }
}
