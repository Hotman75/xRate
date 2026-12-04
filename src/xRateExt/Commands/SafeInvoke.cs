using System;
using System.Threading.Tasks;
using Microsoft.CommandPalette.Extensions;
using Microsoft.CommandPalette.Extensions.Toolkit;
using xRate.Presentation.Palette;

namespace xRateExt.Commands;

/// <summary>
/// Guard of the palette commands (phase 11, V5): an unexpected exception never reaches the COM boundary, it gives the
/// common "Something went wrong" toast instead (<see cref="IPaletteTexts.CommandFailed"/>).
/// </summary>
internal static class SafeInvoke
{
    /// <summary>Runs <paramref name="invoke"/> on the calling thread; on failure, toast + keep the palette open.</summary>
    /// <param name="what">Name of the command, for the debug log.</param>
    public static ICommandResult Run(Func<ICommandResult> invoke, IPaletteTexts texts, string what)
    {
        try
        {
            return invoke();
        }
#pragma warning disable CA1031 // Any failure becomes a toast: the palette must never see an exception.
        catch (Exception ex)
#pragma warning restore CA1031
        {
            Log(what, ex);
            return Failed(texts);
        }
    }

    /// <summary>
    /// Starts <paramref name="work"/> on the thread pool and returns at once (the COM thread is never blocked); the message
    /// it returns (null: none) is shown as a toast when it ends, the common failure toast if it throws.
    /// </summary>
    public static ICommandResult RunInBackground(Func<Task<string?>> work, IPaletteTexts texts, string what)
    {
        _ = Task.Run(async () =>
        {
            string? message;
            try
            {
                message = await work().ConfigureAwait(false);
            }
#pragma warning disable CA1031 // Same as Run, after the command returned.
            catch (Exception ex)
#pragma warning restore CA1031
            {
                Log(what, ex);
                message = texts.CommandFailed;
            }

            StatusToast.Show(message);
        });

        return CommandResult.KeepOpen();
    }

    /// <summary>Common failure result: toast <see cref="IPaletteTexts.CommandFailed"/>, palette kept open.</summary>
    public static ICommandResult Failed(IPaletteTexts texts) =>
        CommandResult.ShowToast(new ToastArgs { Message = texts.CommandFailed, Result = CommandResult.KeepOpen() });

    private static void Log(string what, Exception ex) =>
        System.Diagnostics.Debug.WriteLine($"{what} failed: {ex}");
}
