using System;
using Microsoft.Windows.AppLifecycle;

namespace xRate.App.Hosting;

/// <summary>
/// Phase 11 (PHASE11.md §3.5): launch by the "start with Windows" task (<see cref="ExtendedActivationKind.StartupTask"/>,
/// <c>windows.startupTask</c> of Package.appxmanifest). Decides, with <c>StartupWindowPolicy</c>, whether xRate starts
/// hidden in the notification area; a startup activation redirected to a running instance shows nothing.
/// </summary>
internal static class StartupActivation
{
    /// <summary>True when <paramref name="args"/> is a startup task activation; false when unreadable.</summary>
    public static bool IsStartupTask(AppActivationArguments? args)
    {
        if (args is null) return false;
        try
        {
            return args.Kind == ExtendedActivationKind.StartupTask;
        }
        catch (Exception ex)
        {
            System.Diagnostics.Debug.WriteLine($"StartupActivation: activation kind unreadable: {ex.Message}");
            return false;
        }
    }
}
