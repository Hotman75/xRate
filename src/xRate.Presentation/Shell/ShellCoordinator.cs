using CommunityToolkit.Mvvm.ComponentModel;
using xRate.Core.Settings;
using xRate.Presentation.Abstractions;

namespace xRate.Presentation.Shell;

/// <summary>
/// Window lifecycle: main / compact switch, global hotkey,
/// a window's X (hide != close), activation coming from elsewhere, exit; and the need for the notification icon
/// (<see cref="IsTrayIconNeeded"/>: <c>StayInTray</c> or no visible window, never in demo).
/// Pure logic over <see cref="IShellWindows"/>; call on the UI thread.
/// </summary>
public sealed partial class ShellCoordinator : ObservableObject, IDisposable
{
    private readonly IShellWindows _windows;
    private readonly IPreferencesService _preferences;
    private readonly IUiDispatcher _dispatcher;
    private readonly Func<bool> _isTrayAvailable;
    private bool _disposed;

    /// <param name="windows">Application windows.</param>
    /// <param name="preferences">Preferences (<see cref="AppPreferences.StayInTray"/>, reread at each decision).</param>
    /// <param name="dispatcher">UI thread (preference changes may arrive from elsewhere).</param>
    /// <param name="demoMode">Demo mode: never an icon, exit when the last window closes.</param>
    /// <param name="isTrayAvailable">Icon really present in the notification area (null: always true).
    /// Unavailable: <c>StayInTray</c> is ignored on close, so as never to leave a ghost process.</param>
    public ShellCoordinator(
        IShellWindows windows,
        IPreferencesService preferences,
        IUiDispatcher dispatcher,
        bool demoMode = false,
        Func<bool>? isTrayAvailable = null)
    {
        _windows = windows ?? throw new ArgumentNullException(nameof(windows));
        _preferences = preferences ?? throw new ArgumentNullException(nameof(preferences));
        _dispatcher = dispatcher ?? throw new ArgumentNullException(nameof(dispatcher));
        IsDemoMode = demoMode;
        _isTrayAvailable = isTrayAvailable ?? (() => true);

        IsTrayIconNeeded = ComputeTrayIconNeeded();
        _preferences.Changed += OnPreferencesChanged;
    }

    /// <summary>Demo mode (neither icon nor hotkey).</summary>
    public bool IsDemoMode { get; }

    /// <summary>True after <see cref="Quit"/> or an exit by closing: no command has any effect anymore.</summary>
    public bool HasExited { get; private set; }

    /// <summary>Notification icon needed: <c>StayInTray</c> or no visible window; always false in demo.</summary>
    [ObservableProperty]
    public partial bool IsTrayIconNeeded { get; private set; }

    /// <summary>"Compact mode" button (main, icon menu): hides the main window, shows the compact one.</summary>
    public void ShowCompactMode()
    {
        if (!CanAct()) return;
        if (_windows.IsMainVisible) _windows.HideMain();
        _windows.ShowCompact();
        Refresh();
    }

    /// <summary>"Expand" button of the compact window: hides the compact window, shows the main one.</summary>
    public void Expand()
    {
        if (!CanAct()) return;
        if (_windows.IsCompactVisible) _windows.HideCompact();
        _windows.ShowMain();
        Refresh();
    }

    /// <summary>Global hotkey: shows the compact window, or hides it if it is visible (the main one is untouched).</summary>
    public void ToggleCompact()
    {
        if (!CanAct()) return;
        if (_windows.IsCompactVisible) _windows.HideCompact();
        else _windows.ShowCompact();
        Refresh();
    }

    /// <summary>
    /// X of <paramref name="window"/>: hides it; exit if no window is visible anymore and
    /// <c>StayInTray</c> is off (always in demo: no icon, never a ghost process).
    /// </summary>
    /// <returns>True if the application exits.</returns>
    public bool CloseWindow(ShellWindow window)
    {
        if (!CanAct()) return false;
        if (window == ShellWindow.Main)
        {
            if (_windows.IsMainVisible) _windows.HideMain();
        }
        else if (_windows.IsCompactVisible)
        {
            _windows.HideCompact();
        }

        if (!AnyWindowVisible() && (IsDemoMode || !StayInTray || !IsTrayAvailable()))
        {
            Quit();
            return true;
        }

        Refresh();
        return false;
    }

    /// <summary>Second instance, <c>xrate://</c> link, click on the icon, "Open xRate": shows and activates the main window.</summary>
    public void ActivateMain()
    {
        if (!CanAct()) return;
        _windows.ShowMain();
        Refresh();
    }

    /// <summary>"Quit xRate": single exit (<see cref="IShellWindows.Exit"/>), only once.</summary>
    public void Quit()
    {
        if (_disposed || HasExited) return;
        HasExited = true;
        IsTrayIconNeeded = false;
        _windows.Exit();
    }

    /// <summary>Recomputes <see cref="IsTrayIconNeeded"/> (visibility changed outside the coordinator).</summary>
    public void Refresh()
    {
        if (_disposed || HasExited) return;
        IsTrayIconNeeded = ComputeTrayIconNeeded();
    }

    public void Dispose()
    {
        if (_disposed) return;
        _disposed = true;
        _preferences.Changed -= OnPreferencesChanged;
    }

    private bool StayInTray => _preferences.Current.StayInTray;

    private bool CanAct() => !_disposed && !HasExited;

    private bool IsTrayAvailable()
    {
        try
        {
            return _isTrayAvailable();
        }
        catch (Exception)
        {
            return false;
        }
    }

    private bool AnyWindowVisible() => _windows.IsMainVisible || _windows.IsCompactVisible;

    private bool ComputeTrayIconNeeded() => !IsDemoMode && (StayInTray || !AnyWindowVisible());

    private void OnPreferencesChanged(object? sender, EventArgs e)
    {
        if (_dispatcher.HasThreadAccess) Refresh();
        else _dispatcher.Post(Refresh);
    }
}
