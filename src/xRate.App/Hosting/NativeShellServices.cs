using System;
using System.Diagnostics;
using xRate.App.Interop;
using xRate.App.Notifications;
using xRate.App.Services;
using xRate.App.Tray;
using xRate.Presentation.Abstractions;

namespace xRate.App.Hosting;

/// <summary>
/// Native resources of the shell (never in demo): hidden message window, global shortcut, notification area icon
/// and its menu. Created in two steps on the UI thread — <see cref="Create"/> (HiddenWindow → GlobalHotkeyService)
/// then <see cref="CreateTray"/> (TrayIconImage → TrayIcon → NativeTrayMenu, once the main window exists for its DPI; the image follows the taskbar
/// theme and DPI through TrayIconRefreshWatcher) —
/// and released in reverse order by <see cref="Dispose"/>, HiddenWindow last.
/// Phase 7b: clipboard reader (owner = hidden window) and conversion notifier; the file dialogs belong to the main
/// window (<c>MainWindow.FileDialogs</c>) and the tray popup to <see cref="QuickConvertHost"/>.
/// </summary>
public sealed class NativeShellServices : IDisposable
{
    private TrayIconImage? _iconImage;
    private TrayIconRefreshWatcher? _refreshWatcher;
    private nint _dpiReferenceWindow;
    private bool _disposed;

    private NativeShellServices(HiddenWindow window, GlobalHotkeyService hotkey)
    {
        Window = window;
        Hotkey = hotkey;
        // Phase 7b: the clipboard is opened by the hidden window (T0.3); the selection copy goes through SendInput.
        ClipboardReader = new ClipboardReader(() => window.Handle);
        ConversionNotifier = new ConversionNotifier();
    }

    /// <summary>Hidden top-level window receiving WM_HOTKEY and the icon messages.</summary>
    public HiddenWindow Window { get; }

    /// <summary>Global shortcut registration.</summary>
    public GlobalHotkeyService Hotkey { get; }

    /// <summary>
    /// Phase 7b: clipboard text read without the focus (Win32, owner = <see cref="Window"/>) and copy of the selection
    /// (<see cref="SelectionCopier"/>, through <see cref="IClipboardReader.TryCopySelection"/>).
    /// </summary>
    public IClipboardReader ClipboardReader { get; }

    /// <summary>Phase 7b: notification of a clipboard conversion (a click opens the pair).</summary>
    public IConversionNotifier ConversionNotifier { get; }

    /// <summary>Notification area icon; null before <see cref="CreateTray"/>.</summary>
    public TrayIcon? TrayIcon { get; private set; }

    /// <summary>Icon menu; null before <see cref="CreateTray"/>.</summary>
    public NativeTrayMenu? TrayMenu { get; private set; }

    /// <summary>Hidden window then global shortcut service.</summary>
    public static NativeShellServices Create()
    {
        var window = new HiddenWindow();
        try
        {
            return new NativeShellServices(window, new GlobalHotkeyService(window));
        }
        catch
        {
            window.Dispose();
            throw;
        }
    }

    /// <summary>Icon image (DPI of <paramref name="dpiReferenceWindow"/>), icon, menu. Idempotent.</summary>
    public void CreateTray(nint dpiReferenceWindow)
    {
        ObjectDisposedException.ThrowIf(_disposed, this);
        if (TrayIcon is not null) return;
        _dpiReferenceWindow = dpiReferenceWindow;
        _iconImage = TrayIconImage.LoadForWindow(dpiReferenceWindow);
        TrayIcon = new TrayIcon(Window, _iconImage.Handle);
        TrayMenu = new NativeTrayMenu(Window);
        _refreshWatcher = new TrayIconRefreshWatcher(Window, RefreshIcon);
    }

    /// <summary>
    /// Reloads the icon image for the current taskbar theme and DPI (theme or scale change), then swaps it in the area;
    /// the previous image is released afterwards.
    /// </summary>
    public void RefreshIcon()
    {
        if (_disposed || TrayIcon is null) return;
        try
        {
            var previous = _iconImage;
            _iconImage = TrayIconImage.LoadForWindow(_dpiReferenceWindow);
            TrayIcon.SetIcon(_iconImage.Handle);
            previous?.Dispose();
        }
        catch (Exception ex)
        {
            Debug.WriteLine($"NativeShellServices: icon not refreshed: {ex.Message}");
        }
    }

    /// <summary>Reverse order: menu, icon (removed from the area), image, shortcut (unregistered), hidden window.</summary>
    public void Dispose()
    {
        if (_disposed) return;
        _disposed = true;
        TrayMenu = null;
        Try(() => _refreshWatcher?.Dispose());
        _refreshWatcher = null;
        Try(() => TrayIcon?.Dispose());
        TrayIcon = null;
        Try(() => _iconImage?.Dispose());
        _iconImage = null;
        Try(Hotkey.Dispose);
        Try(Window.Dispose);
    }

    private static void Try(Action action)
    {
        try
        {
            action();
        }
        catch (Exception ex)
        {
            Debug.WriteLine($"NativeShellServices: release failed: {ex.Message}");
        }
    }
}
