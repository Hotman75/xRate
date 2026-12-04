using System;
using System.Threading;
using Microsoft.UI.Dispatching;
using Microsoft.UI.Xaml;
using Microsoft.Windows.AppLifecycle;
using xRate.App.Com;
using xRate.App.Hosting;
using xRate.App.Notifications;
using xRate.Presentation.Launch;

namespace xRate.App;

public class Program
{
    /// <summary>Single instance key of the app.</summary>
    internal const string InstanceKey = "xRate_GUI_Instance";

    /// <summary>Key of the demo instance (runs beside the user's instance, never redirected to it).</summary>
    internal const string DemoInstanceKey = "xRate_GUI_Instance_Demo";

    [STAThread]
    static void Main(string[] args)
    {
        WinRT.ComWrappersSupport.InitializeComWrappers();

        // Phase 6: headless COM modes (widget provider, background task) before anything else (no single
        // instance, no UI); returns once the server has exited.
        if (ComServerHost.Run(ProcessModeParser.Parse(args))) return;

        // Notifications (never in demo): Register() before any GetActivatedEventArgs() (LaunchOptionsReader below
        // reads it), so a cold start by a click is an AppNotification activation, redirected below to the main
        // instance like xrate:// when another instance runs. The arguments are checked regardless of the
        // activation kind: a superset of the real demo flag, so a demo never registers.
        if (!LaunchOptionsParser.Parse(args, Environment.GetEnvironmentVariable(LaunchOptionsReader.DemoEnvironmentVariable)).Demo)
        {
            AppNotificationRegistration.TryRegister();
        }

        // --demo, --lang, --theme, --size, --screen or XRATE_DEMO (never from an xrate:// URI).
        var launch = LaunchOptionsReader.Read();

        var instance = AppInstance.FindOrRegisterForKey(launch.Demo ? DemoInstanceKey : InstanceKey);

        if (!instance.IsCurrent)
        {
            var activatedArgs = AppInstance.GetCurrent().GetActivatedEventArgs();

            instance.RedirectActivationToAsync(activatedArgs).GetAwaiter().GetResult();
            // This short-lived process registered above: withdraw it (only itself, the main instance stays
            // registered) so a click arriving while it exits is not routed to a dying process.
            AppNotificationRegistration.TryUnregister();
            return;
        }

        // Before Application.Start: demo language, otherwise reset (the override is persisted by Windows).
        StartupLanguage.ApplyBeforeStart(launch);
        // Phase 8: culture of the numbers and dates (same override, demo --lang included), before any composition.
        StartupCulture.Apply(StartupLanguage.EffectiveOverride);

        Application.Start((p) =>
        {
            var context = new DispatcherQueueSynchronizationContext(DispatcherQueue.GetForCurrentThread());
            SynchronizationContext.SetSynchronizationContext(context);
            new App(launch);
        });
    }
}
