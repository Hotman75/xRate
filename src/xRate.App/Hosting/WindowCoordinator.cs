using System;
using System.ComponentModel;
using System.Diagnostics;
using System.Threading.Tasks;
using Microsoft.UI.Windowing;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using xRate.App.Interop;
using xRate.App.Services;
using xRate.App.Views;
using xRate.Presentation.Abstractions;
using xRate.Presentation.Hotkeys;
using xRate.Presentation.Launch;
using xRate.Presentation.Onboarding;
using xRate.Presentation.Rating;
using xRate.Presentation.Shell;
using xRate.Presentation.Tray;
using xRate.Presentation.ViewModels;

namespace xRate.App.Hosting;

/// <summary>
/// Windows of the process (PHASE4-5 §2): <see cref="IShellWindows"/> for the <see cref="ShellCoordinator"/>
/// (main and compact windows shown / hidden, never closed before the exit), hidden window, global shortcut and
/// notification area icon (not in demo), X of the windows intercepted (hide), welcome dialog on the first display,
/// rating prompt on activation, single exit <see cref="ExitAsync"/>. Preferences flushed on every hide.
/// UI thread only.
/// </summary>
public sealed class WindowCoordinator : IShellWindows
{
    /// <summary>Bound of the preferences flush at exit.</summary>
    public static readonly TimeSpan ShutdownFlushTimeout = TimeSpan.FromSeconds(3);

    private readonly AppHost _host;
    private readonly LaunchOptions _launch;
    private readonly bool _isDemo;

    private NativeShellServices? _native;
    private HotkeyController? _hotkeys;
    private SettingsViewModel? _settings;
    private RatingPromptViewModel? _rating;
    private ConversionTracker? _conversions;
    private TrayViewModel? _tray;
    private AnnouncerTargetSwitcher? _announcerTargets;
    private MainWindow? _main;
    private nint _mainHwnd;
    private CompactWindowHost? _compact;
    private CopyFeedbackViewModel? _compactCopy;
    private ShellCoordinator? _shell;

    private bool _welcomePending;
    private bool _welcomeOpen;
    private bool _mainClosed;
    private bool _exiting;
    private Task? _exitTask;

    public WindowCoordinator(AppHost host, LaunchOptions launch)
    {
        _host = host ?? throw new ArgumentNullException(nameof(host));
        _launch = launch ?? throw new ArgumentNullException(nameof(launch));
        _isDemo = launch.Demo;
    }

    /// <summary>Window lifecycle; null before <see cref="Start"/>.</summary>
    public ShellCoordinator? Shell => _shell;

    /// <summary>Main window; null before <see cref="Start"/>.</summary>
    public MainWindow? MainWindow => _main;

    /// <summary>
    /// Creates the services and the main window, shows the start window (main; compact for the demo screen
    /// <see cref="DemoScreen.Compact"/>), then the notification icon (after a window is visible: no flash).
    /// </summary>
    public void Start()
    {
        if (_main is not null) throw new InvalidOperationException("WindowCoordinator.Start must be called once.");

        // 1. Hidden window + global shortcut (never in demo).
        if (!_isDemo)
        {
            try
            {
                _native = NativeShellServices.Create();
                _hotkeys = ShellViewModelsFactory.CreateHotkeys(_host, _native.Hotkey);
                _hotkeys.Pressed += OnHotkeyPressed;
                _hotkeys.Start();
            }
            catch (Exception ex)
            {
                // Without the hidden window: no shortcut, no icon; the windows still work.
                Debug.WriteLine($"WindowCoordinator: native shell unavailable: {ex.Message}");
                _hotkeys?.Dispose();
                _hotkeys = null;
                _native?.Dispose();
                _native = null;
            }
        }

        // 2. ViewModels shared with the main window.
        _settings = ShellViewModelsFactory.CreateSettings(_host, _hotkeys);
        _settings.PropertyChanged += OnSettingsPropertyChanged;
        _rating = ShellViewModelsFactory.CreateRatingPrompt(_host, new StoreReviewService(() => _mainHwnd), _isDemo);

        // 3. Main window (created hidden).
        IDefaultPairStore defaultPairs = _isDemo ? new DemoDefaultPairStore() : new DefaultPairStore();
        _main = new MainWindow(defaultPairs, _settings, _rating);
        _mainHwnd = WinRT.Interop.WindowNative.GetWindowHandle(_main);
        if (_isDemo && _launch.Width is int width && _launch.Height is int height) _main.ResizeTo(width, height);

        _main.AppWindow.Closing += OnMainClosing;
        _main.Closed += OnMainClosed;
        _main.Activated += OnMainActivated;
        _main.CompactModeRequested += OnCompactModeRequested;

        _announcerTargets = new AnnouncerTargetSwitcher(_host.Announcer);
        _announcerTargets.Track(_main, _main.Screen.LiveRegion);

        // 4. Lifecycle, conversions count, welcome.
        // Icon unavailable (taskbar missing, NIM_ADD failed): StayInTray is ignored on close (no ghost process).
        _shell = new ShellCoordinator(
            this, _host.Core.Preferences, _host.Dispatcher, _isDemo, () => _native?.TrayIcon?.IsAdded == true);
        _conversions = ShellViewModelsFactory.CreateConversionTracker(_host, _isDemo);
        _welcomePending = OnboardingViewModel.ShouldShow(_host.Core.Preferences.Current, _launch);
        if (_welcomePending) _main.Screen.Loaded += OnMainScreenLoaded;

        // 5. Start window.
        if (_isDemo && _launch.Screen == DemoScreen.Compact) _shell.ShowCompactMode();
        else _shell.ActivateMain();

        // 6. Notification icon, once a window is visible.
        if (_native is not null)
        {
            try
            {
                _native.CreateTray(_mainHwnd);
                _native.TrayMenu!.ItemInvoked += OnTrayItemInvoked;
                _tray = ShellViewModelsFactory.CreateTray(_host, _native.TrayIcon!, _native.TrayMenu, _shell);
            }
            catch (Exception ex)
            {
                Debug.WriteLine($"WindowCoordinator: notification icon unavailable: {ex.Message}");
            }
        }
    }

    // ---------- IShellWindows ----------

    public bool IsMainVisible => _main is not null && !_mainClosed && _main.AppWindow.IsVisible;

    public bool IsCompactVisible => _compact?.IsVisible == true;

    public void ShowMain()
    {
        if (_main is null || _mainClosed || _exiting) return;
        _main.AppWindow.Show(true);
        _main.Activate();
        ForegroundWindow.Bring(_mainHwnd);
    }

    public void HideMain()
    {
        if (_main is null || _mainClosed) return;
        _main.AppWindow.Hide();
        FlushAfterHide(_main.FlushPlacementAsync());
    }

    public void ShowCompact()
    {
        if (_exiting) return;
        EnsureCompact()?.Show();
    }

    public void HideCompact()
    {
        if (_compact is null) return;
        _compact.Hide();
        FlushAfterHide(_compact.FlushPlacementAsync());
    }

    public void Exit() => _ = ExitAsync();

    // ---------- Exit ----------

    /// <summary>
    /// Single exit: icon removed, shortcut unregistered, windows closed, board disposed, preferences flushed
    /// (bounded to <see cref="ShutdownFlushTimeout"/>), then <c>Application.Current.Exit()</c>. Idempotent.
    /// </summary>
    public Task ExitAsync() => _exitTask ??= ExitCoreAsync();

    private async Task ExitCoreAsync()
    {
        _exiting = true;

        try
        {
            // Icon first (never a ghost icon), then the shortcut.
            if (_native?.TrayMenu is { } menu) menu.ItemInvoked -= OnTrayItemInvoked;
            Try(() => _tray?.Dispose());
            _tray = null;
            if (_hotkeys is not null) _hotkeys.Pressed -= OnHotkeyPressed;
            Try(() => _hotkeys?.Dispose());
            Try(() => _conversions?.Dispose());
            if (_settings is not null) _settings.PropertyChanged -= OnSettingsPropertyChanged;

            // Windows (their placement trackers save on Closed, through the shared updater).
            Try(() => _compact?.CloseForExit());
            Try(() => _compact?.Dispose());
            if (_main is not null && !_mainClosed) Try(_main.Close);
            Try(() => _compact?.ViewModel.Dispose());
            Try(() => _compactCopy?.Dispose());
            Try(() => _settings?.Dispose());
            Try(() => _announcerTargets?.Dispose());
            _host.Announcer.Attach(null);

            Try(() => (_host.Board as IDisposable)?.Dispose());
            await FlushPreferencesAsync(ShutdownFlushTimeout);

            Try(() => _shell?.Dispose());
            Try(() => _native?.Dispose());
            _native = null;
        }
        finally
        {
            // Always leave, even if a step above threw (never a process without windows nor icon).
            StartupLanguage.RestoreAfterDemo();
            Application.Current.Exit();
        }
    }

    /// <summary>Flushes the pending preferences, waiting at most <paramref name="timeout"/>.</summary>
    private async Task FlushPreferencesAsync(TimeSpan timeout)
    {
        try
        {
            var flush = _host.PreferencesUpdater.FlushAsync();
            if (await Task.WhenAny(flush, Task.Delay(timeout)) != flush)
            {
                Debug.WriteLine($"Preferences flush did not complete within {timeout.TotalSeconds:0} s: pending changes may be lost.");
                return;
            }
            await flush;
        }
        catch (Exception ex)
        {
            Debug.WriteLine($"Preferences flush failed: {ex.Message}");
        }
    }

    /// <summary>A hidden window may never come back (exit from the icon, session end): placement then preferences saved now.</summary>
    private async void FlushAfterHide(Task placementSave)
    {
        try
        {
            await placementSave;
            await _host.PreferencesUpdater.FlushAsync();
        }
        catch (Exception ex)
        {
            Debug.WriteLine($"Preferences flush after hide failed: {ex.Message}");
        }
    }

    // ---------- Compact window ----------

    private CompactWindowHost? EnsureCompact()
    {
        if (_compact is not null) return _compact;
        if (_shell is null) return null;

        _compactCopy = ShellViewModelsFactory.CreateCopyFeedback(_host);
        var viewModel = ShellViewModelsFactory.CreateCompact(_host, _compactCopy, _shell);
        _compact = new CompactWindowHost(_host, viewModel);
        _compact.Window.CloseRequested += OnCompactCloseRequested;
        _compact.Window.Activated += OnCompactActivated;

        // Live region of the compact window (the announcer follows the active window).
        if (_compact.Window.Content is Panel root && _announcerTargets is not null)
        {
            var region = AnnouncerTargetSwitcher.CreateLiveRegion("CompactLiveRegionText");
            root.Children.Add(region);
            _announcerTargets.Track(_compact.Window, region);
        }

        UpdateCompactHotkeyText();
        return _compact;
    }

    private void OnCompactActivated(object sender, WindowActivatedEventArgs args)
    {
        if (_exiting || args.WindowActivationState == WindowActivationState.Deactivated || _main is null) return;
        // Same refresh as the main window (settings.json re-read, rates refreshed if stale): the board is shared.
        _ = _main.ViewModel.OnActivatedAsync();
    }

    private void OnCompactCloseRequested(object? sender, EventArgs e) =>
        // Raised from AppWindow.Closing (cancelled): handled after it returns.
        _host.Dispatcher.Post(() => _shell?.CloseWindow(ShellWindow.Compact));

    /// <summary>Reminder on the compact window only when the shortcut really works (empty in demo, off, conflict).</summary>
    private void UpdateCompactHotkeyText()
    {
        if (_compact is null || _settings is null) return;
        _compact.HotkeyText = _settings.HotkeyEnabled && _settings.HotkeyStatus == HotkeyRegistration.Registered
            ? _settings.HotkeyText
            : string.Empty;
    }

    private void OnSettingsPropertyChanged(object? sender, PropertyChangedEventArgs e)
    {
        if (e.PropertyName is nameof(SettingsViewModel.HotkeyText) or nameof(SettingsViewModel.HotkeyStatus)
            or nameof(SettingsViewModel.HotkeyEnabled) or null or "")
            UpdateCompactHotkeyText();
    }

    // ---------- Main window ----------

    private void OnCompactModeRequested(object? sender, EventArgs e) => _shell?.ShowCompactMode();

    private void OnMainClosing(AppWindow sender, AppWindowClosingEventArgs args)
    {
        if (_exiting) return;
        // X, Alt+F4, taskbar "Close window": hidden, exit decided by the coordinator.
        args.Cancel = true;
        _host.Dispatcher.Post(() => _shell?.CloseWindow(ShellWindow.Main));
    }

    private void OnMainClosed(object sender, WindowEventArgs args)
    {
        _mainClosed = true;
        if (_main is not null)
        {
            _main.AppWindow.Closing -= OnMainClosing;
            _main.Closed -= OnMainClosed;
            _main.Activated -= OnMainActivated;
            _main.CompactModeRequested -= OnCompactModeRequested;
            _main.Screen.Loaded -= OnMainScreenLoaded;
        }
        // Closed without going through the exit (should not happen): never keep a process without main window.
        if (!_exiting) _ = ExitAsync();
    }

    private void OnMainActivated(object sender, WindowActivatedEventArgs args)
    {
        if (_exiting || _main is null || args.WindowActivationState == WindowActivationState.Deactivated) return;
        _rating?.TryShowOnActivation(_main.IsEditing, _welcomePending || _welcomeOpen);
    }

    private async void OnMainScreenLoaded(object sender, RoutedEventArgs e)
    {
        if (_main is null) return;
        _main.Screen.Loaded -= OnMainScreenLoaded;
        if (_exiting || !_welcomePending) return;
        if (_main.Screen.XamlRoot is not { } xamlRoot)
        {
            // No dialog possible: stop blocking the rating prompt (shown again at the next launch).
            _welcomePending = false;
            return;
        }

        _welcomeOpen = true;
        var onboarding = ShellViewModelsFactory.CreateOnboarding(_host);
        try
        {
            await WelcomeDialog.ShowAsync(xamlRoot, onboarding);
        }
        catch (Exception ex)
        {
            Debug.WriteLine($"WindowCoordinator: welcome dialog failed: {ex.Message}");
        }
        finally
        {
            onboarding.Dispose();
            _welcomeOpen = false;
            _welcomePending = false;
        }
    }

    // ---------- Shortcut and icon ----------

    private void OnHotkeyPressed(object? sender, EventArgs e) => _shell?.ToggleCompact();

    private void OnTrayItemInvoked(object? sender, int id) => _tray?.OnMenuItemChosen(id);

    private static void Try(Action action)
    {
        try
        {
            action();
        }
        catch (Exception ex)
        {
            Debug.WriteLine($"WindowCoordinator: exit step failed: {ex.Message}");
        }
    }
}
