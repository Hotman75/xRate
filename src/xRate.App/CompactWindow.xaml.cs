using System;
using System.ComponentModel;
using Microsoft.UI.Windowing;
using Microsoft.UI.Xaml;
using xRate.App.Windowing;
using xRate.Presentation.ViewModels;
using xRate.Presentation.Windowing;

namespace xRate.App;

/// <summary>
/// Compact window (T13; R5: width 300, height following <see cref="CompactViewModel.VisibleRowCount"/> through
/// <see cref="CompactLayout.HeightFor"/>, logical pixels at the window DPI): no system title bar, not resizable by the user, hidden from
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
    private CompactViewModel? _viewModel;
    private bool _allowClose;
    private bool _isClosed;

    public CompactWindow()
    {
        InitializeComponent();

        _chrome = new CompactWindowChrome(this, WindowSizeSpec.Compact);
        if (AlwaysActiveAcrylicBackdrop.IsSupported)
            SystemBackdrop = new AlwaysActiveAcrylicBackdrop();
        else
            FallbackBackground.Visibility = Visibility.Visible;

        _chrome.ResizeClient();
        _chrome.Attach(WindowRoot, ContentView.DragRegion);

        AppWindow.Closing += OnAppWindowClosing;
        Closed += OnClosed;
    }

    /// <summary>Close request (system close, Alt+F4) that was cancelled: the host hides the window.</summary>
    public event EventHandler? CloseRequested;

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

    /// <summary>Window height from the number of visible rows (R5: 1 to 6, the list scrolls beyond).</summary>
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
        _chrome.Dispose();
    }
}
