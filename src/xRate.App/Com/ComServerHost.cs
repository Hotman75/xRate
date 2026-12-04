using System;
using System.Threading;
using Microsoft.Windows.Widgets.Providers;
using Shmuelie.WinRTServer;
using Shmuelie.WinRTServer.CsWinRT;
using Windows.ApplicationModel.Background;
using xRate.App.Background;
using xRate.App.Hosting;
using xRate.App.Widgets;
using xRate.Presentation.Launch;

namespace xRate.App.Com;

/// <summary>
/// Headless COM server modes of xRate.App.exe (Shmuelie.WinRTServer, as src/xRateExt/Program.cs and
/// prototypes/WidgetProto): widget provider and background task. Called by Program.Main right after
/// <c>InitializeComWrappers</c>, before the single instance and any UI; runs on a dedicated MTA thread because
/// Main is STA (required by WinUI). Blocks until the server exits.
/// </summary>
public static class ComServerHost
{
    /// <summary>Upper bound of the background task server lifetime (Windows cancels a task after about 30 s).</summary>
    public static readonly TimeSpan BackgroundTaskMaxLifetime = TimeSpan.FromSeconds(60);

    /// <summary>Delay before stopping the server, so the last COM call can return to its client.</summary>
    private static readonly TimeSpan StopGrace = TimeSpan.FromMilliseconds(500);

    /// <summary>
    /// Serves <paramref name="mode"/> on an MTA thread and returns when the server exits.
    /// Returns false (nothing done) for <see cref="ProcessMode.Gui"/>.
    /// </summary>
    public static bool Run(ProcessMode mode)
    {
        switch (mode)
        {
            case ProcessMode.WidgetProvider:
                RunOnMtaThread(RunWidgetProvider);
                return true;
            case ProcessMode.BackgroundTask:
                RunOnMtaThread(RunBackgroundTask);
                return true;
            default:
                return false;
        }
    }

    /// <summary>Runs <paramref name="body"/> on a new foreground MTA thread and waits for it.</summary>
    public static void RunOnMtaThread(Action body)
    {
        ArgumentNullException.ThrowIfNull(body);
        var thread = new Thread(() => body()) { IsBackground = false, Name = "xRate.ComServer" };
        thread.SetApartmentState(ApartmentState.MTA);
        thread.Start();
        thread.Join();
    }

    /// <summary>
    /// Widget provider (<c>-RegisterProcessAsComServer</c>): one <see cref="RateWidgetProvider"/> shared by every
    /// activation; exits on <see cref="ComServer.Empty"/> (no live object) or when the last widget is deleted.
    /// </summary>
    public static void RunWidgetProvider()
    {
        HeadlessHost host;
        try
        {
            host = HeadlessHost.Create();
        }
        catch
        {
            return; // Unreadable data folder...: the host will retry the activation later.
        }

        // Not disposed: a late callback (Empty, DeleteWidget) may still set it while the process ends.
        var exit = new ManualResetEventSlim(false);
        using var provider = new RateWidgetProvider(
            host.Rates, host.Preferences, host.WidgetUpdater, host.Launcher, () => exit.Set());

        var server = new ComServer();
        try
        {
            server.RegisterClass<RateWidgetProvider, IWidgetProvider>(() => provider);
            server.Empty += (_, _) => exit.Set();
            server.Start();

            exit.Wait();
            Thread.Sleep(StopGrace);
        }
        finally
        {
            server.Stop();
            server.UnsafeDispose();
        }
    }

    /// <summary>
    /// Background task (<c>-RegisterBackgroundTaskServer</c>): serves <see cref="RateCheckTask"/>, exits once the
    /// task is finished (at most <see cref="BackgroundTaskMaxLifetime"/>).
    /// </summary>
    public static void RunBackgroundTask()
    {
        HeadlessHost host;
        try
        {
            host = HeadlessHost.Create();
        }
        catch
        {
            return;
        }

        var run = host.CreateBackgroundAlertRun();
        // Not disposed: a task finishing after the time limit may still set it while the process ends.
        var completed = new ManualResetEventSlim(false);
        // Parallel activations (two triggers close together) share the process: the end is signalled only when the
        // last running task finishes, not the first one.
        int running = 0;

        var server = new ComServer();
        try
        {
            server.RegisterClass<RateCheckTask, IBackgroundTask>(() =>
            {
                Interlocked.Increment(ref running);
                return new RateCheckTask(ct => run.RunAsync(ct), () =>
                {
                    if (Interlocked.Decrement(ref running) == 0) completed.Set();
                });
            });
            server.Start();

            completed.Wait(BackgroundTaskMaxLifetime);
            Thread.Sleep(StopGrace);
        }
        finally
        {
            server.Stop();
            server.UnsafeDispose();
        }
    }
}
