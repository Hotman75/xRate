using System;
using Microsoft.CommandPalette.Extensions.Toolkit;

namespace xRateExt.Commands;

/// <summary>
/// Toast shown after a command already returned (background work: favorite edit, refresh, app launch), through the
/// Toolkit <see cref="ToastStatusMessage"/>. Never throws: a toast that cannot be shown is dropped.
/// </summary>
internal static class StatusToast
{
    /// <summary>Shows <paramref name="message"/>; nothing when it is null or empty.</summary>
    public static void Show(string? message)
    {
        if (string.IsNullOrEmpty(message)) return;

        try
        {
            new ToastStatusMessage(message).Show();
        }
#pragma warning disable CA1031 // Host gone or palette closed: the toast is only informative.
        catch (Exception ex)
#pragma warning restore CA1031
        {
            System.Diagnostics.Debug.WriteLine($"Toast failed: {ex.Message}");
        }
    }
}
