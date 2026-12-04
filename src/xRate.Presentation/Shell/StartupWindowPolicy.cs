namespace xRate.Presentation.Shell;

/// <summary>
/// Phase 11 (PHASE11.md §3.5): whether xRate starts hidden in the notification area at sign-in. Hidden only when all
/// conditions hold: activation by the startup task, "Keep in tray" on, welcome completed and not in demo mode. In any
/// other case the main window opens normally (never an invisible process; the caller also shows the window when the
/// tray icon cannot be created).
/// </summary>
public static class StartupWindowPolicy
{
    /// <summary>True: create the tray icon and do not activate the main window.</summary>
    /// <param name="isStartupTaskActivation">Activation kind is <c>ExtendedActivationKind.StartupTask</c>.</param>
    /// <param name="stayInTray"><c>AppPreferences.StayInTray</c>.</param>
    /// <param name="onboardingCompleted"><c>AppPreferences.Onboarding.Completed</c> (the welcome dialog needs a window).</param>
    /// <param name="isDemo">Demo mode (screenshots): always a visible window.</param>
    public static bool ShouldStartHidden(bool isStartupTaskActivation, bool stayInTray, bool onboardingCompleted, bool isDemo) =>
        isStartupTaskActivation && stayInTray && onboardingCompleted && !isDemo;
}
