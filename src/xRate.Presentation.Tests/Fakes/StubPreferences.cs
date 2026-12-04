using xRate.Core.Settings;

namespace xRate.Presentation.Tests.Fakes;

/// <summary>
/// Préférences en mémoire : <see cref="UpdateAsync"/> joue le rôle du point d'écriture unique
/// (muter, lever <see cref="Changed"/>) et enregistre les appels.
/// </summary>
internal sealed class StubPreferences : IPreferencesService
{
    /// <summary>
    /// Préférences courantes. Graphe déplié : les tests du graphe ont été écrits avec ce défaut, devenu « replié » pour
    /// une nouvelle installation (RETOURS-TESTS §7 R3) ; les tests du repli le fixent eux-mêmes.
    /// </summary>
    public AppPreferences Current { get; private set; } = new() { IsChartExpanded = true };

    public event EventHandler? Changed;

    /// <summary>Nombre d'écritures reçues via <see cref="UpdateAsync"/>.</summary>
    public int UpdateCount { get; private set; }

    /// <summary>Exception levée par <see cref="UpdateAsync"/> (écriture impossible) ; null = succès.</summary>
    public Exception? UpdateFailure { get; set; }

    public Task SaveAsync(AppPreferences p, CancellationToken ct = default)
    {
        Current = p;
        Changed?.Invoke(this, EventArgs.Empty);
        return Task.CompletedTask;
    }

    /// <summary>Délégué d'écriture à passer aux ViewModels.</summary>
    public Task UpdateAsync(Action<AppPreferences> mutate)
    {
        UpdateCount++;
        if (UpdateFailure is { } failure) return Task.FromException(failure);
        mutate(Current);
        Changed?.Invoke(this, EventArgs.Empty);
        return Task.CompletedTask;
    }

    /// <summary>Changement venu d'ailleurs (autre fenêtre, fichier) : mute puis lève <see cref="Changed"/>.</summary>
    public void ChangeExternally(Action<AppPreferences> mutate)
    {
        mutate(Current);
        Changed?.Invoke(this, EventArgs.Empty);
    }
}
