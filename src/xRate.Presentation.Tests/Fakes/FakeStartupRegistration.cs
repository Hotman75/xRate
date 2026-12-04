using xRate.Presentation.Abstractions;

namespace xRate.Presentation.Tests.Fakes;

/// <summary>
/// Simulated start with Windows. <see cref="State"/> plays the system state; <see cref="EnableResult"/> the
/// response of Windows to an activation request (null: accepted -> Enabled); <see cref="Gate"/> holds the responses.
/// </summary>
internal sealed class FakeStartupRegistration : IStartupRegistration
{
    public StartupState State { get; set; } = StartupState.Disabled;

    /// <summary>State returned by <see cref="RequestEnableAsync"/>; null: activation accepted (Enabled).</summary>
    public StartupState? EnableResult { get; set; }

    /// <summary>If not null, each response waits for this task (Windows operation in progress).</summary>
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
