namespace xRate.Presentation.Abstractions;

/// <summary>
/// Phase 11: "start with Windows" (implemented by the app over <c>Windows.ApplicationModel.StartupTask</c>; absent in
/// demo mode or without package identity). Off by default, only turned on by the user. Never throws.
/// </summary>
public interface IStartupRegistration
{
    /// <summary>Current state, read from Windows on each call (the user may change it in Windows settings).</summary>
    Task<StartupState> GetStateAsync();

    /// <summary>
    /// Asks Windows to turn the task on; returns the resulting state (<see cref="StartupState.Enabled"/> when accepted,
    /// unchanged when refused or locked: <see cref="StartupState.DisabledByUser"/>, policies).
    /// </summary>
    Task<StartupState> RequestEnableAsync();

    /// <summary>
    /// Turns the task off on a freshly read task (no effect when locked or unavailable); returns the state read after
    /// the change (no separate read needed).
    /// </summary>
    Task<StartupState> DisableAsync();
}
