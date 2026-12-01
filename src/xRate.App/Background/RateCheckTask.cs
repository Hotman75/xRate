using System;
using System.Runtime.InteropServices;
using System.Threading;
using System.Threading.Tasks;
using Windows.ApplicationModel.Background;
using xRate.App.Com;

namespace xRate.App.Background;

/// <summary>
/// COM entry point of the hourly alert check (CLSID given to <c>SetTaskEntryPointClsid</c> by
/// <see cref="BackgroundAlertTaskRegistrar"/>). Activated by backgroundtaskhost.exe through UniversalBGTask, which
/// starts <c>xRate.App.exe -RegisterBackgroundTaskServer -Embedding</c> (<see cref="ComServerHost.RunBackgroundTask"/>).
/// </summary>
/// <remarks>
/// <see cref="Run"/> arrives on an MTA thread: notifications must be shown on STA (the notifier does it).
/// The work is cut after <see cref="Timeout"/> (Windows cancels a task after about 30 s).
/// </remarks>
[ComVisible(true)]
[Guid(ComClassIds.BackgroundTask)]
public sealed partial class RateCheckTask : IBackgroundTask
{
    /// <summary>Maximum duration of one check (refresh, alerts, notifications, widgets).</summary>
    public static readonly TimeSpan Timeout = TimeSpan.FromSeconds(25);

    private readonly Func<CancellationToken, Task> _run;
    private readonly Action _completed;

    /// <param name="run">The check itself (<c>BackgroundAlertRun.RunAsync</c>); should not throw.</param>
    /// <param name="completed">Called once the task is finished (the COM server then exits).</param>
    public RateCheckTask(Func<CancellationToken, Task> run, Action completed)
    {
        _run = run ?? throw new ArgumentNullException(nameof(run));
        _completed = completed ?? throw new ArgumentNullException(nameof(completed));
    }

    public void Run(IBackgroundTaskInstance taskInstance)
    {
        var deferral = taskInstance.GetDeferral();
        var cts = new CancellationTokenSource(Timeout);
        taskInstance.Canceled += (_, _) => TryCancel(cts);

        _ = RunAsync(deferral, cts);
    }

    private async Task RunAsync(BackgroundTaskDeferral deferral, CancellationTokenSource cts)
    {
        try
        {
            await _run(cts.Token).ConfigureAwait(false);
        }
        catch
        {
            // A failed check must still complete the deferral.
        }
        finally
        {
            cts.Dispose();
            try
            {
                deferral.Complete();
            }
            catch
            {
                // Task already canceled by Windows.
            }
            _completed();
        }
    }

    private static void TryCancel(CancellationTokenSource cts)
    {
        try
        {
            cts.Cancel();
        }
        catch (ObjectDisposedException)
        {
            // Already finished.
        }
    }
}
