using xRate.Presentation.Abstractions;

namespace xRate.Presentation.Tests.Fakes;

/// <summary>
/// Phase 11 : démarrage avec Windows simulé. <see cref="State"/> joue l'état système ; <see cref="EnableResult"/> la
/// réponse de Windows à une demande d'activation (null : acceptée → Enabled) ; <see cref="Gate"/> retient les réponses.
/// </summary>
internal sealed class FakeStartupRegistration : IStartupRegistration
{
    public StartupState State { get; set; } = StartupState.Disabled;

    /// <summary>État rendu par <see cref="RequestEnableAsync"/> ; null : activation acceptée (Enabled).</summary>
    public StartupState? EnableResult { get; set; }

    /// <summary>Si non null, chaque réponse attend cette tâche (opération Windows en cours).</summary>
    public Task? Gate { get; set; }

    public int GetCount { get; private set; }

    public int EnableCount { get; private set; }

    public int DisableCount { get; private set; }

    public async Task<StartupState> GetStateAsync()
    {
        GetCount++;
        var state = State; // read now, answered later (a stale answer when the state changes meanwhile)
        if (Gate is { } gate) await gate;
        return state;
    }

    public async Task<StartupState> RequestEnableAsync()
    {
        EnableCount++;
        if (Gate is { } gate) await gate;
        if (State == StartupState.Disabled) State = EnableResult ?? StartupState.Enabled;
        return State;
    }

    public async Task<StartupState> DisableAsync()
    {
        DisableCount++;
        if (Gate is { } gate) await gate;
        if (State == StartupState.Enabled) State = StartupState.Disabled;
        return State;
    }
}
