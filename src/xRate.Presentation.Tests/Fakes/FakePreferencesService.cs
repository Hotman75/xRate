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

    /// <summary>
    /// Si non null, SaveAsync attend cette tâche avant d'écrire (écriture « en cours », fichier pas encore à jour).
    /// </summary>
    public Task? SaveGate { get; set; }

    /// <summary>Terminée quand un SaveAsync attend <see cref="SaveGate"/>.</summary>
    public TaskCompletionSource SaveStarted { get; } = new(TaskCreationOptions.RunContinuationsAsynchronously);

    public async Task SaveAsync(AppPreferences p, CancellationToken ct = default)
    {
        ArgumentNullException.ThrowIfNull(p);
        if (SaveGate is { } gate)
        {
            SaveStarted.TrySetResult();
            await gate.ConfigureAwait(false);
        }
        SaveCount++;
        Saved.Add(p);
        Current = p;
        Changed?.Invoke(this, EventArgs.Empty);
    }

    /// <summary>Simule une modification externe (autre process) : remplace Current et lève Changed.</summary>
    public void ReplaceExternally(AppPreferences p)
    {
        Current = p;
        Changed?.Invoke(this, EventArgs.Empty);
    }
}
