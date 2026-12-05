using System;
using System.Threading.Tasks;
using Microsoft.CommandPalette.Extensions;
using Microsoft.CommandPalette.Extensions.Toolkit;

namespace xRateExt.Helpers;

/// <summary>
/// Indeterminate status message ("Refreshing rates…") of the page while a manual refresh runs. Overlapping refreshes
/// share one message, hidden when the last one ends. Thread-safe; never throws (no host, host gone: nothing shown).
/// <para>
/// The Toolkit's <see cref="ExtensionHost.ShowStatus"/> / <see cref="ExtensionHost.HideStatus"/> start a task each and
/// do not wait for it, so a quick show then hide could reach the host in the wrong order. Here every call goes to the
/// host itself (<see cref="ExtensionHost.Host"/>) and is awaited in turn on one chain of tasks: the host always sees
/// show and hide in the order they were asked. A delayed safety hide follows the last end, in case the host dropped one.
/// </para>
/// </summary>
internal sealed class RefreshStatus
{
    /// <summary>Delay of the safety hide after the last refresh ended.</summary>
    internal static readonly TimeSpan SafetyHideDelay = TimeSpan.FromSeconds(2);

    private readonly StatusMessage _message;
    private readonly object _gate = new();
    private Task _chain = Task.CompletedTask;
    private int _running;
    private int _burst; // incremented by each first Begin: a safety hide only applies to the burst it was scheduled for

    /// <param name="text">Text of the message.</param>
    public RefreshStatus(string text)
    {
        _message = new StatusMessage
        {
            Message = text,
            State = MessageState.Info,
            Progress = new ProgressState { IsIndeterminate = true },
        };
    }

    /// <summary>A refresh starts: the message is shown by the first one.</summary>
    public void Begin()
    {
        lock (_gate)
        {
            if (_running++ != 0) return;
            _burst++;
            Enqueue(ShowAsync, "show");
        }
    }

    /// <summary>A refresh ended: the message is hidden by the last one, then hidden again after a delay (safety).</summary>
    public void End()
    {
        lock (_gate)
        {
            if (_running == 0 || --_running != 0) return;
            Enqueue(HideAsync, "hide");
            int burst = _burst;
            _ = SafetyHideAsync(burst);
        }
    }

    private async Task SafetyHideAsync(int burst)
    {
        await Task.Delay(SafetyHideDelay).ConfigureAwait(false);
        lock (_gate)
        {
            // Nothing running and no new burst since: hide again (no-op for the host when already hidden).
            if (_running == 0 && _burst == burst) Enqueue(HideAsync, "safety hide");
        }
    }

    /// <summary>Appends <paramref name="call"/> to the chain (caller holds the lock): it starts once the previous one ended.</summary>
    private void Enqueue(Func<Task> call, string what)
    {
        _chain = _chain.ContinueWith(
            _ => RunAsync(call, what),
            TaskScheduler.Default).Unwrap();
    }

    private Task ShowAsync() =>
        ExtensionHost.Host?.ShowStatus(_message, StatusContext.Page).AsTask() ?? Task.CompletedTask;

    private Task HideAsync() =>
        ExtensionHost.Host?.HideStatus(_message).AsTask() ?? Task.CompletedTask;

    private static async Task RunAsync(Func<Task> call, string what)
    {
        try
        {
            await call().ConfigureAwait(false);
        }
#pragma warning disable CA1031 // The status is only informative: the refresh goes on.
        catch (Exception ex)
#pragma warning restore CA1031
        {
            System.Diagnostics.Debug.WriteLine($"Refresh status {what} failed: {ex.Message}");
        }
    }
}
