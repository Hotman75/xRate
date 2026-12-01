using System;
using System.Runtime.ExceptionServices;
using System.Threading;

namespace xRate.App.Notifications;

/// <summary>
/// Runs an action on a single-threaded apartment thread. <c>AppNotificationManager.Show()</c> fails with
/// 0x80070032 on an MTA thread (COM server modes: background task, widget provider), but works on STA
/// (verified in prototypes/WidgetProto).
/// </summary>
internal static class StaThreadRunner
{
    /// <summary>
    /// Runs <paramref name="action"/> directly when the current thread is already STA, otherwise on a new STA
    /// thread, and waits for it. An exception thrown by <paramref name="action"/> is rethrown on the caller.
    /// </summary>
    public static void Run(Action action)
    {
        ArgumentNullException.ThrowIfNull(action);

        if (Thread.CurrentThread.GetApartmentState() == ApartmentState.STA)
        {
            action();
            return;
        }

        ExceptionDispatchInfo? error = null;
        var thread = new Thread(() =>
        {
            try
            {
                action();
            }
            catch (Exception ex)
            {
                error = ExceptionDispatchInfo.Capture(ex);
            }
        })
        {
            IsBackground = true,
            Name = "xRate.Sta"
        };
        thread.SetApartmentState(ApartmentState.STA);
        thread.Start();
        thread.Join();

        error?.Throw();
    }
}
