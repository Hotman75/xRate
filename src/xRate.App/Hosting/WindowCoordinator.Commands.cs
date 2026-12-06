using System;
using System.Diagnostics;
using System.Threading.Tasks;
using Microsoft.UI.Dispatching;
using Microsoft.UI.Xaml;
using xRate.App.Interop;
using xRate.Presentation.Clipboard;
using xRate.Presentation.Launch;

namespace xRate.App.Hosting;

/// <summary>
/// Commands of the Jump List tasks (<see cref="ActivationRoute"/>): compact window, "Quick convert" popup anchored to the
/// cursor, clipboard converted into a notification (clipboard only, never the selection). Each one falls back to the
/// main window when its feature is unavailable (no native shell, popup not created). UI thread only.
/// </summary>
public sealed partial class WindowCoordinator
{
    /// <summary>
    /// Runs <paramref name="route"/> (<see cref="ActivationRoute.CompactWindow"/>, <see cref="ActivationRoute.QuickConvert"/>
    /// or <see cref="ActivationRoute.ConvertClipboard"/>; anything else is ignored). With
    /// <paramref name="afterMainLoaded"/> (cold start), waits for the main screen to be loaded so the start window does
    /// not take the focus back from the popup. Ignored while the welcome dialog is pending or open.
    /// </summary>
    public void RunCommand(ActivationRoute route, bool afterMainLoaded)
    {
        if (_exiting || _shell is null) return;
        if (route is not (ActivationRoute.CompactWindow or ActivationRoute.QuickConvert or ActivationRoute.ConvertClipboard)) return;

        // The welcome dialog comes first (pending or open, cold start or task clicked while it is shown): the task is
        // ignored, not replayed afterwards. A task clicked while xRate runs brings the main window (and the dialog) forward.
        if (_welcomePending || _welcomeOpen)
        {
            if (!afterMainLoaded) _shell.ActivateMain();
            return;
        }

        if (!afterMainLoaded)
        {
            RunCommandNow(route);
            return;
        }

        if (_main is not { } main) return;

        if (main.Screen.XamlRoot is not null)
        {
            // Already loaded: after the pending layout and activation work.
            main.DispatcherQueue.TryEnqueue(DispatcherQueuePriority.Low, () => RunCommandNow(route));
            return;
        }

        void OnLoaded(object sender, RoutedEventArgs e)
        {
            main.Screen.Loaded -= OnLoaded;
            main.DispatcherQueue.TryEnqueue(DispatcherQueuePriority.Low, () => RunCommandNow(route));
        }
        main.Screen.Loaded += OnLoaded;
    }

    private void RunCommandNow(ActivationRoute route)
    {
        // Re-checked: a command deferred until the main screen loads may run once the welcome dialog is pending.
        if (_exiting || _shell is null || _welcomePending || _welcomeOpen) return;
        try
        {
            switch (route)
            {
                case ActivationRoute.CompactWindow:
                    _shell.ShowCompactMode();
                    break;
                case ActivationRoute.QuickConvert:
                    ShowQuickConvert();
                    break;
                case ActivationRoute.ConvertClipboard:
                    ConvertClipboard();
                    break;
            }
        }
        catch (Exception ex)
        {
            Debug.WriteLine($"WindowCoordinator: command {route} failed: {ex.Message}");
        }
    }

    /// <summary>"Quick convert" popup at the cursor (tray click, Jump List or global shortcut); main window when unavailable.</summary>
    private void ShowQuickConvert()
    {
        if (_exiting) return;
        if (EnsureQuickConvert() is { } popup)
        {
            popup.Show(CursorPosition.AnchorOrWorkAreaCenter());
            return;
        }
        _shell?.ActivateMain();
    }

    /// <summary>Clipboard text converted, result in a notification; main window when the conversion is unavailable.</summary>
    private void ConvertClipboard()
    {
        if (_clipboardConversion is { } conversion)
        {
            _ = SafeConvertClipboardAsync(conversion);
            return;
        }
        _shell?.ActivateMain();
    }

    private static async Task SafeConvertClipboardAsync(ClipboardConversionController conversion)
    {
        try
        {
            await conversion.ConvertClipboardAsync();
        }
        catch (Exception ex)
        {
            Debug.WriteLine($"WindowCoordinator: clipboard conversion failed: {ex.GetType().Name}");
        }
    }
}
