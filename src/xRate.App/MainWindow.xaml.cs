using Microsoft.UI.Windowing;
using Microsoft.UI.Xaml;
using System;
using xRate.App.Hosting;
using xRate.App.Services;
using xRate.App.Windowing;
using xRate.Presentation.ViewModels;
using xRate.Presentation.Windowing;

namespace xRate.App;

/// <summary>
/// Main window shell (phase 3): sizing and saved placement, custom title bar, Mica, theme (<see cref="AppearanceBinder"/>),
/// hosting of the v2 screen (<see cref="Views.MainView"/>), activation refresh and "synced N min ago" timer.
/// The v1.1 interface is kept unchanged in <see cref="Views.Legacy.V1MainView"/> (compiled, not displayed).
/// The preferences flush on close stays in App.Window_Closed (subscribed after this constructor).
/// </summary>
public sealed partial class MainWindow : Window
{
    private readonly AppHost _host;
    private readonly MainViewModel _viewModel;
    private readonly SyncRefreshTimer _syncTimer;
    private readonly AppearanceBinder? _appearanceBinder;
    private WindowSizer? _windowSizer;
    private WindowPlacementTracker? _placementTracker;
    private bool _isClosed;

    public MainWindow()
    {
        _host = AppHost.Current ?? throw new InvalidOperationException("AppHost.Create must run before MainWindow.");

        this.InitializeComponent();
        SetupWindow();

        _viewModel = MainViewModelFactory.Create(_host, new DefaultPairStore());
        MainScreen.Initialize(_viewModel, _host.Texts, _host.Announcer);

        // Theme + accent (caption buttons included) from the settings, followed on every change.
        if (_viewModel.Settings is { } settings)
        {
            _appearanceBinder = new AppearanceBinder(_host.Appearance, settings, this);
        }
        else
        {
            var prefs = _host.Core.Preferences.Current;
            _host.Appearance.Register(this);
            _host.Appearance.Apply(prefs.Theme, prefs.UseWindowsAccent);
        }

        _syncTimer = new SyncRefreshTimer(DispatcherQueue, _viewModel.Sync.Update);
        _syncTimer.Start();
        UpdateSyncTimer();

        this.Activated += MainWindow_Activated;
        AppWindow.Changed += AppWindow_Changed;
        this.Closed += MainWindow_Closed;
    }

    private void SetupWindow()
    {
        var prefs = _host.Core.Preferences.Current;

        // Minimum size + saved placement (or default size centered), then placement saved through the shared updater.
        _windowSizer = new WindowSizer(this, WindowSizeSpec.Main);
        _windowSizer.ApplyInitialPlacement(prefs.MainPlacement);

        var updater = _host.PreferencesUpdater;
        _placementTracker = new WindowPlacementTracker(this, placement => updater.UpdateAsync(p => p.MainPlacement = placement));
        _placementTracker.SetKnownPlacement(prefs.MainPlacement);

        this.ExtendsContentIntoTitleBar = true;
        this.SetTitleBar(AppTitleBar);
    }

    private void MainWindow_Activated(object sender, WindowActivatedEventArgs args)
    {
        if (_isClosed || args.WindowActivationState == WindowActivationState.Deactivated) return;
        // Re-reads settings.json (the extension may have rewritten it), refreshes if stale; never throws.
        _ = _viewModel.OnActivatedAsync();
    }

    private void AppWindow_Changed(AppWindow sender, AppWindowChangedEventArgs args) => UpdateSyncTimer();

    /// <summary>"synced N min ago" ticks only while the window is shown and not minimized.</summary>
    private void UpdateSyncTimer()
    {
        if (_isClosed) return;
        bool isMinimized = AppWindow.Presenter is OverlappedPresenter { State: OverlappedPresenterState.Minimized };
        _syncTimer.SetVisible(AppWindow.IsVisible && !isMinimized);
    }

    private void MainWindow_Closed(object sender, WindowEventArgs args)
    {
        _isClosed = true;
        this.Activated -= MainWindow_Activated;
        AppWindow.Changed -= AppWindow_Changed;
        _syncTimer.Dispose();
        _appearanceBinder?.Dispose();
        _viewModel.Dispose();
    }
}
