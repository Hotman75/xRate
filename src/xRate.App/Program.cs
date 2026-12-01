using System;
using System.Threading;
using Microsoft.UI.Dispatching;
using Microsoft.UI.Xaml;
using Microsoft.Windows.AppLifecycle;
using xRate.App.Hosting;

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

        // --demo, --lang, --theme, --size, --screen or XRATE_DEMO (never from an xrate:// URI).
        var launch = LaunchOptionsReader.Read();

        var instance = AppInstance.FindOrRegisterForKey(launch.Demo ? DemoInstanceKey : InstanceKey);

        if (!instance.IsCurrent)
        {
            var activatedArgs = AppInstance.GetCurrent().GetActivatedEventArgs();

            instance.RedirectActivationToAsync(activatedArgs).GetAwaiter().GetResult();
            return;
        }

        // Before Application.Start: demo language, otherwise reset (the override is persisted by Windows).
        StartupLanguage.ApplyBeforeStart(launch);

        Application.Start((p) =>
        {
            var context = new DispatcherQueueSynchronizationContext(DispatcherQueue.GetForCurrentThread());
            SynchronizationContext.SetSynchronizationContext(context);
            new App(launch);
        });
    }
}
