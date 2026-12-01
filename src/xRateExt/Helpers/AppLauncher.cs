using System;
using System.Diagnostics;
using Windows.System;

namespace xRateExt.Helpers;

/// <summary>Opens the desktop app through its <c>xrate://</c> protocol, otherwise its Microsoft Store page.</summary>
internal static class AppLauncher
{
    private const string StoreUri = "ms-windows-store://pdp/?ProductId=9NM38WVXBCRQ";
    private const string StoreWebUrl = "https://apps.microsoft.com/detail/9NM38WVXBCRQ";

    /// <summary>Opens <c>xrate://</c>.</summary>
    public static void Launch() => Launch(new Uri("xrate://"));

    /// <summary>Opens <paramref name="xrateUri"/> if the app handles it, otherwise the Store page.</summary>
    public static void Launch(Uri xrateUri)
    {
        try
        {
            var supportStatus = Launcher
                .QueryUriSupportAsync(xrateUri, LaunchQuerySupportType.Uri)
                .GetAwaiter()
                .GetResult();

            if (supportStatus == LaunchQuerySupportStatus.Available)
                _ = Launcher.LaunchUriAsync(xrateUri);
            else
                _ = Launcher.LaunchUriAsync(new Uri(StoreUri));
        }
        catch
        {
            Process.Start(new ProcessStartInfo(StoreWebUrl) { UseShellExecute = true });
        }
    }
}
