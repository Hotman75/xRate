using System;
using System.Diagnostics;
using System.Threading.Tasks;
using Microsoft.CommandPalette.Extensions;
using Microsoft.CommandPalette.Extensions.Toolkit;
using Windows.System;
using xRate.Presentation.Palette;
using xRateExt.Commands;

namespace xRateExt.Helpers;

/// <summary>Opens the desktop app through its <c>xrate://</c> protocol, otherwise its Microsoft Store page.</summary>
/// <remarks>
/// Phase 11 (V7): never blocks the COM thread (the presence of the app is known in advance, <see cref="AppPresence"/>),
/// <see cref="Process.Start(ProcessStartInfo)"/> is guarded, the palette is dismissed only when the app is launched, and
/// a missing app is announced by a toast before its Store page opens.
/// </remarks>
internal static class AppLauncher
{
    private const string StoreUri = "ms-windows-store://pdp/?ProductId=9NM38WVXBCRQ";
    private const string StoreWebUrl = "https://apps.microsoft.com/detail/9NM38WVXBCRQ";

    /// <summary>Default <c>xrate://</c> uri (opens the app on its last state).</summary>
    public static Uri AppUri { get; } = new("xrate://");

    /// <summary>Opens <c>xrate://</c> (fire and forget, Store page when the app is missing).</summary>
    public static void Launch() => Launch(AppUri);

    /// <summary>Opens <paramref name="xrateUri"/> if the app handles it, otherwise the Store page. Returns at once.</summary>
    public static void Launch(Uri xrateUri) => _ = LaunchOrStoreAsync(xrateUri, texts: null);

    /// <summary>
    /// Result of a command opening <paramref name="xrateUri"/>: app known as installed, launched and palette dismissed;
    /// known as missing, toast "xRate isn't installed" then the Store page; not known yet, the check and the launch run
    /// in the background (palette kept open, toast if the app is missing).
    /// </summary>
    public static ICommandResult Open(Uri xrateUri, IPaletteTexts texts)
    {
        switch (AppPresence.Known)
        {
            case true:
                _ = LaunchAppAsync(xrateUri, texts);
                return CommandResult.Dismiss();

            case false:
                _ = OpenStoreAsync();
                AppPresence.Invalidate(); // installed since the last check: the next invoke will launch it
                return CommandResult.ShowToast(new ToastArgs { Message = texts.AppNotInstalled, Result = CommandResult.KeepOpen() });

            default:
                _ = LaunchOrStoreAsync(xrateUri, texts);
                return CommandResult.KeepOpen();
        }
    }

    /// <summary>Checks the presence of the app, then launches it or (toast first when <paramref name="texts"/> is given) opens the Store page.</summary>
    private static async Task LaunchOrStoreAsync(Uri xrateUri, IPaletteTexts? texts)
    {
        try
        {
            if (await AppPresence.CheckAsync().ConfigureAwait(false))
            {
                await LaunchAppAsync(xrateUri, texts).ConfigureAwait(false);
                return;
            }

            if (texts is not null) StatusToast.Show(texts.AppNotInstalled);
            await OpenStoreAsync().ConfigureAwait(false);
        }
#pragma warning disable CA1031 // Background launch: never an unobserved exception.
        catch (Exception ex)
#pragma warning restore CA1031
        {
            Debug.WriteLine($"App launch failed: {ex.Message}");
        }
    }

    /// <summary>Launches the app; when Windows refuses (app removed since the check), toast then Store page.</summary>
    private static async Task LaunchAppAsync(Uri xrateUri, IPaletteTexts? texts)
    {
        bool launched;
        try
        {
            launched = await Launcher.LaunchUriAsync(xrateUri).AsTask().ConfigureAwait(false);
        }
#pragma warning disable CA1031 // Launch refused: same as a missing app.
        catch (Exception ex)
#pragma warning restore CA1031
        {
            Debug.WriteLine($"xrate:// launch failed: {ex.Message}");
            launched = false;
        }

        if (launched) return;

        AppPresence.Invalidate();
        if (texts is not null) StatusToast.Show(texts.AppNotInstalled);
        await OpenStoreAsync().ConfigureAwait(false);
    }

    /// <summary>Store app page, otherwise the web page; never throws.</summary>
    private static async Task OpenStoreAsync()
    {
        try
        {
            if (await Launcher.LaunchUriAsync(new Uri(StoreUri)).AsTask().ConfigureAwait(false)) return;
        }
#pragma warning disable CA1031 // Store app unavailable: web page instead.
        catch (Exception ex)
#pragma warning restore CA1031
        {
            Debug.WriteLine($"Store launch failed: {ex.Message}");
        }

        try
        {
            Process.Start(new ProcessStartInfo(StoreWebUrl) { UseShellExecute = true })?.Dispose();
        }
#pragma warning disable CA1031 // No browser either: nothing more to try.
        catch (Exception ex)
#pragma warning restore CA1031
        {
            Debug.WriteLine($"Store web page failed: {ex.Message}");
        }
    }
}
