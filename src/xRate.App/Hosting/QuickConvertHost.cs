using System;
using Microsoft.UI.Dispatching;
using Microsoft.UI.Windowing;
using Microsoft.UI.Xaml;
using Windows.Graphics;
using xRate.App.Appearance;
using xRate.App.Tray;
using xRate.App.Views;
using xRate.Presentation.Abstractions;
using xRate.Presentation.Quick;
using xRate.Presentation.Tray;
using xRate.Presentation.ViewModels;
using WindowingRect = xRate.Presentation.Windowing.ScreenRect;

namespace xRate.App.Hosting;

/// <summary>
/// Hosts the "Quick convert" window of the tray icon (phase 7b §2.4): <see cref="QuickConvertWindow"/> holding a
/// <see cref="QuickConvertView"/>, placed by <see cref="TrayPopupPlacement"/> next to the taskbar of the anchor's
/// monitor, theme of the app. On each opening the input is reset then focused; the ViewModel's CloseRequested
/// (Enter after a copy, Escape) hides it. Never in demo (no tray icon). Only <see cref="CloseForExit"/> closes the window.
/// UI thread only.
/// </summary>
public sealed class QuickConvertHost : IDisposable
{
    private readonly QuickConvertWindow _window;
    private readonly QuickConvertView _view;
    private readonly QuickConvertViewModel _viewModel;
    private readonly CopyFeedbackViewModel _copy;
    private readonly AppearanceService _appearance;
    private double _lastContentHeight;
    private bool _disposed;

    /// <param name="viewModel">Quick convert ViewModel, owned (disposed) by this host.</param>
    /// <param name="copy">Its "Copied" feedback, owned (disposed) by this host.</param>
    public QuickConvertHost(AppHost host, QuickConvertViewModel viewModel, CopyFeedbackViewModel copy)
    {
        ArgumentNullException.ThrowIfNull(host);
        _viewModel = viewModel ?? throw new ArgumentNullException(nameof(viewModel));
        _copy = copy ?? throw new ArgumentNullException(nameof(copy));

        _view = new QuickConvertView { ViewModel = viewModel };
        _window = new QuickConvertWindow
        {
            Placement = Place,
            PopupContent = _view,
        };
        _appearance = host.Appearance;
        _appearance.Register(_window);

        _window.Opened += OnOpened;
        _view.SizeChanged += OnViewSizeChanged;
        _viewModel.CloseRequested += OnCloseRequested;
    }

    /// <summary>The popup shown by the tray menu entry "Quick convert".</summary>
    public ITrayPopup Popup => _window;

    /// <summary>Really closes the window (application exit only).</summary>
    public void CloseForExit() => _window.CloseForExit();

    public void Dispose()
    {
        if (_disposed) return;
        _disposed = true;
        _window.Opened -= OnOpened;
        _view.SizeChanged -= OnViewSizeChanged;
        _viewModel.CloseRequested -= OnCloseRequested;
        _appearance.Unregister(_window);
        _viewModel.Dispose();
        _copy.Dispose();
    }

    private void OnOpened(object? sender, EventArgs e)
    {
        _viewModel.Reset();
        // After the activation is processed: focus in the input, text selected.
        _window.DispatcherQueue.TryEnqueue(DispatcherQueuePriority.Low, () =>
        {
            if (!_disposed && _window.IsShown) _view.FocusInput();
        });
    }

    private void OnCloseRequested(object? sender, EventArgs e) => _window.Hide();

    /// <summary>Result, details or error shown / hidden: the window follows the height of its content.</summary>
    private void OnViewSizeChanged(object sender, SizeChangedEventArgs e)
    {
        if (Math.Abs(e.NewSize.Height - _lastContentHeight) < 0.5) return;
        _lastContentHeight = e.NewSize.Height;
        if (_window.IsShown) _window.RefreshLayout();
    }

    /// <summary>
    /// <see cref="TrayPopupPlacement.Place"/> with the monitor bounds of the anchor (taskbar edge) and a margin at
    /// the monitor scale (the window is <see cref="QuickConvertWindow.LogicalWidth"/> logical pixels wide).
    /// </summary>
    private static ScreenPoint Place(ScreenPoint anchor, int width, int height, WindowingRect workArea)
    {
        var display = DisplayArea.GetFromPoint(new PointInt32(anchor.X, anchor.Y), DisplayAreaFallback.Nearest);
        var outer = display?.OuterBounds ?? new RectInt32(workArea.X, workArea.Y, workArea.Width, workArea.Height);
        var monitor = new ScreenRect(outer.X, outer.Y, outer.Width, outer.Height);
        var work = new ScreenRect(workArea.X, workArea.Y, workArea.Width, workArea.Height);

        double scale = Math.Max(1.0, width / QuickConvertWindow.LogicalWidth);
        int margin = (int)Math.Round(TrayPopupPlacement.DefaultMargin * scale);
        return TrayPopupPlacement.Place(anchor, width, height, monitor, work, margin);
    }
}
