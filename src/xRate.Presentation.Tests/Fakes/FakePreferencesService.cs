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
        if (SaveFailure is { } failure) throw failure;
        SaveCount++;
        Saved.Add(p);
        Current = p;
        if (RaiseChangedOnSave) Changed?.Invoke(this, EventArgs.Empty);
    }

    /// <summary>Exception levée par SaveAsync (fichier verrouillé…) ; null = succès.</summary>
    public Exception? SaveFailure { get; set; }

    /// <summary>False : SaveAsync ne lève pas Changed (service qui ignore ses propres écritures).</summary>
    public bool RaiseChangedOnSave { get; set; } = true;

    /// <summary>Simule une modification externe pas encore signalée (Changed non levé).</summary>
    public void ReplaceSilently(AppPreferences p) => Current = p;

    /// <summary>
    /// Simule une écriture de l'extension sur disque que <see cref="Current"/> n'a pas encore vue (relecture limitée
    /// à une fois par seconde) : seul <see cref="ReadLatest"/> la charge, et lève alors Changed.
    /// </summary>
    public void WriteOnDiskUnnoticed(AppPreferences p) => _onDisk = p;

    private AppPreferences? _onDisk;

    /// <summary>Nombre d'appels à <see cref="ReadLatest"/>.</summary>
    public int ReadLatestCount { get; private set; }

    /// <summary>Comme PreferencesService : charge une écriture externe pas encore vue, puis lève Changed.</summary>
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

    /// <summary>Simule une modification externe (autre process) : remplace Current et lève Changed.</summary>
    public void ReplaceExternally(AppPreferences p)
    {
        Current = p;
        Changed?.Invoke(this, EventArgs.Empty);
    }
}
