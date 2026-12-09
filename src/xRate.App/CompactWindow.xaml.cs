using System;
using System.ComponentModel;
using Microsoft.UI.Windowing;
using Microsoft.UI.Xaml;
using xRate.App.Windowing;
using xRate.Core.Settings;
using xRate.Presentation.ViewModels;
using xRate.Presentation.Windowing;

namespace xRate.App;

/// <summary>
/// Compact window (default width 300, height following <see cref="CompactViewModel.VisibleRowCount"/> through
/// <see cref="CompactLayout.HeightFor"/>, logical pixels at the window DPI): no system title bar, resizable from its
/// borders (the chosen size then replaces the automatic one, <see cref="UserSize"/>; minimum 300 x input + 1 row; a double-click
/// on the top bar goes back to the automatic size, <see cref="AutomaticSizeRestored"/>), hidden from
/// Alt+Tab and the taskbar (<see cref="CompactWindowChrome"/>), acrylic kept when inactive
/// (<see cref="AlwaysActiveAcrylicBackdrop"/>, solid background when unsupported), always on top while
/// <see cref="CompactViewModel.IsPinned"/>. Content: <see cref="Views.CompactView"/>.
/// It never closes itself: the system close (Alt+F4…) is cancelled and raises <see cref="CloseRequested"/>, the host
/// hides it; only <see cref="CloseForExit"/> really closes it. Placement and theme registration are left to the host.
/// </summary>
[System.Diagnostics.CodeAnalysis.SuppressMessage("Design", "CA1001",
    Justification = "The chrome is disposed in Closed: a Window is never disposed, its lifetime ends with Close.")]
public sealed partial class CompactWindow : Window
{
    private readonly CompactWindowChrome _chrome;
    private readonly WindowSizer _sizer;
    private CompactViewModel? _viewModel;
    private bool _allowClose;
    private bool _isClosed;

    public CompactWindow()
    {
        InitializeComponent();

        _chrome = new CompactWindowChrome(this, WindowSizeSpec.Compact);
        // Minimum size while the user drags a border (WM_GETMINMAXINFO); placement stays with the host.
        _sizer = new WindowSizer(this, WindowSizeSpec.Compact)
        {
            MaximumContent = (CompactPreferences.MaxWidth, CompactPreferences.MaxHeight),
        };
        if (AlwaysActiveAcrylicBackdrop.IsSupported)
            SystemBackdrop = new AlwaysActiveAcrylicBackdrop();
        else
            FallbackBackground.Visibility = Visibility.Visible;

        _chrome.ResizeClient();
        _chrome.Attach(WindowRoot, ContentView.DragRegion);
        _chrome.FrameChanged += OnChromeFrameChanged;
        _sizer.CaptionDoubleClicked += OnCaptionDoubleClicked;

        AppWindow.Closing += OnAppWindowClosing;
        Closed += OnClosed;
    }

    /// <summary>Close request (system close, Alt+F4) that was cancelled: the host hides the window.</summary>
    public event EventHandler? CloseRequested;

    /// <summary>The user went back to the automatic size (double-click on the top bar): the saved size is to be cleared.</summary>
    public event EventHandler? AutomaticSizeRestored;

    /// <summary>Size chosen by the user (logical pixels of the content), or null while the size is automatic.</summary>
    public (int Width, int Height)? UserSize => _chrome.IsUserSized ? (_chrome.ContentWidth, _chrome.ContentHeight) : null;

    /// <summary>Applies a size saved earlier (logical pixels): the number of currencies no longer drives the height.</summary>
    public void ApplyUserSize(int width, int height) => _chrome.SetUserSize(width, height);

    /// <summary>ViewModel (also reachable through <see cref="Initialize"/>).</summary>
    public CompactViewModel? ViewModel => _viewModel;

    /// <summary>Content of the window.</summary>
    public Views.CompactView View => ContentView;

    /// <summary>Shortcut reminder shown on the secondary line ("Ctrl + Alt + X"); empty hides it.</summary>
    public string HotkeyText
    {
        get => ContentView.HotkeyText;
        set => ContentView.HotkeyText = value;
    }

    /// <summary>True when the window is closed (after <see cref="CloseForExit"/>).</summary>
    public bool IsClosed => _isClosed;

    /// <summary>Binds <paramref name="viewModel"/> (view, "always on top" from <see cref="CompactViewModel.IsPinned"/>).</summary>
    public void Initialize(CompactViewModel viewModel)
    {
        ArgumentNullException.ThrowIfNull(viewModel);
        if (_viewModel is not null) _viewModel.PropertyChanged -= OnViewModelPropertyChanged;
        _viewModel = viewModel;
        _viewModel.PropertyChanged += OnViewModelPropertyChanged;
        ContentView.ViewModel = viewModel;
        _chrome.IsAlwaysOnTop = viewModel.IsPinned;
        UpdateHeight();
    }

    /// <summary>Gives the focus to the amount input and selects its text (call after showing/activating the window).</summary>
    public bool FocusAmount() => ContentView.FocusAmount();

    /// <summary>Really closes the window (application exit only).</summary>
    public void CloseForExit()
    {
        if (_isClosed) return;
        _allowClose = true;
        Close();
    }

    private void OnAppWindowClosing(AppWindow sender, AppWindowClosingEventArgs args)
    {
        if (_allowClose) return;
        args.Cancel = true;
        CloseRequested?.Invoke(this, EventArgs.Empty);
    }

    private void OnViewModelPropertyChanged(object? sender, PropertyChangedEventArgs e)
    {
        if (_isClosed || _viewModel is null) return;
        if (string.IsNullOrEmpty(e.PropertyName) || e.PropertyName == nameof(CompactViewModel.IsPinned))
            _chrome.IsAlwaysOnTop = _viewModel.IsPinned;
        if (string.IsNullOrEmpty(e.PropertyName) || e.PropertyName == nameof(CompactViewModel.VisibleRowCount))
            UpdateHeight();
    }

    private void OnCaptionDoubleClicked(object? sender, EventArgs e)
    {
        if (_isClosed || !_chrome.IsUserSized) return;
        _chrome.ResetToAutomatic(CompactLayout.HeightFor(_viewModel?.VisibleRowCount ?? CompactLayout.DefaultVisibleRows));
        AutomaticSizeRestored?.Invoke(this, EventArgs.Empty);
    }

    // The spec minimum is a content size: the resize borders come on top of it.
    private void OnChromeFrameChanged(object? sender, EventArgs e) => _sizer.MinimumFrame = _chrome.Frame ?? default;

    /// <summary>Window height from the number of visible rows (1 to 6, the list scrolls beyond).</summary>
    private void UpdateHeight()
    {
        if (_viewModel is not null) _chrome.SetContentHeight(CompactLayout.HeightFor(_viewModel.VisibleRowCount));
    }

    private void OnClosed(object sender, WindowEventArgs args)
    {
        _isClosed = true;
        AppWindow.Closing -= OnAppWindowClosing;
        Closed -= OnClosed;
        if (_viewModel is not null) _viewModel.PropertyChanged -= OnViewModelPropertyChanged;
        ContentView.ViewModel = null;
        _chrome.FrameChanged -= OnChromeFrameChanged;
        _sizer.CaptionDoubleClicked -= OnCaptionDoubleClicked;
        _chrome.Dispose();
        _sizer.Dispose();
    }
}
