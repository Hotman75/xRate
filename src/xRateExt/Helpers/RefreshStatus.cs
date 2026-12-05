using System;
using Microsoft.CommandPalette.Extensions;
using Microsoft.CommandPalette.Extensions.Toolkit;

namespace xRateExt.Helpers;

/// <summary>
/// Indeterminate status message ("Refreshing rates…") of the page while a manual refresh runs, through
/// <see cref="ExtensionHost.ShowStatus"/> / <see cref="ExtensionHost.HideStatus"/>. Overlapping refreshes share one
/// message, hidden when the last one ends. Thread-safe; never throws (no host, host gone: nothing shown).
/// </summary>
internal sealed class RefreshStatus
{
    private readonly StatusMessage _message;
    private readonly object _gate = new();
    private int _running;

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
            // Under the lock: a show never lands after the hide of the same burst (both calls only post to the host).
            if (_running++ == 0) Run(() => ExtensionHost.ShowStatus(_message, StatusContext.Page), "show");
        }
    }

    /// <summary>A refresh ended: the message is hidden by the last one.</summary>
    public void End()
    {
        lock (_gate)
        {
            if (_running > 0 && --_running == 0) Run(() => ExtensionHost.HideStatus(_message), "hide");
        }
    }

    private static void Run(Action action, string what)
    {
        try
        {
            action();
        }
#pragma warning disable CA1031 // The status is only informative: the refresh goes on.
        catch (Exception ex)
#pragma warning restore CA1031
        {
            System.Diagnostics.Debug.WriteLine($"Refresh status {what} failed: {ex.Message}");
        }
    }
}
