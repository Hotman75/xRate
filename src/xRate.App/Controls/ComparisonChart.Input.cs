using System;
using Microsoft.UI.Input;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Automation;
using Microsoft.UI.Xaml.Automation.Peers;
using Microsoft.UI.Xaml.Input;
using Windows.Foundation;
using Windows.System;
using xRate.Core.Charting;

namespace xRate.App.Controls;

/// <summary>
/// Inputs of <see cref="ComparisonChart"/>: pointer (mouse, pen, touch) and keyboard reading as HistoryChart, plus the
/// phase 11 zoom (selection band, double-click, Ctrl+wheel, « + » « - » « 0 », three-level Esc).
/// </summary>
public sealed partial class ComparisonChart
{
    private uint? _capturedPointerId;
    private bool _pointerOver;
    private bool _announceReading;
    private PlotSelectionController? _selection;

    /// <summary>Selection band released: dates under its edges (forward to ChartViewModel.ZoomToDatesAsync).</summary>
    public event TypedEventHandler<ComparisonChart, PlotDateRange>? RangeSelected;

    /// <summary>Zoom command (« + » « - » « 0 », double-click, Esc without reading); set Handled when it ran.</summary>
    public event TypedEventHandler<ComparisonChart, PlotZoomRequestedEventArgs>? ZoomRequested;

    /// <summary>Ctrl+wheel: +1 next longer preset range, -1 next shorter (forward to ChartViewModel.StepRange).</summary>
    public event TypedEventHandler<ComparisonChart, int>? RangeStepRequested;

    private PlotSelectionController Selector =>
        _selection ??= new PlotSelectionController(Plot, Selection, DateAt, HoverTop);

    private bool IsSelectingRange => _selection?.IsSelecting == true;

    private DateOnly? DateAt(double x) =>
        Layout is { IsEmpty: false } layout && MultiChartHitTester.Nearest(layout, x) is { } hit ? hit.Date : null;

    // ---------- Pointer (mouse, pen, touch) ----------

    private void Plot_PointerPressed(object sender, PointerRoutedEventArgs e)
    {
        if (e.Pointer.PointerDeviceType != PointerDeviceType.Mouse && Plot.CapturePointer(e.Pointer))
            _capturedPointerId = e.Pointer.PointerId;
        else if (Selector.Press(e, Layout is { IsEmpty: false }))
            Focus(FocusState.Pointer);
        RequestHoverAt(e);
    }

    private void Plot_PointerMoved(object sender, PointerRoutedEventArgs e)
    {
        switch (Selector.Move(e))
        {
            case PlotSelectionStep.Started:
                HoverLayer.Visibility = Visibility.Collapsed;
                return;
            case PlotSelectionStep.Moved:
                return;
        }
        // Touch / pen read only while pressed (dragging); the mouse reads on hover.
        if (e.Pointer.PointerDeviceType != PointerDeviceType.Mouse && _capturedPointerId != e.Pointer.PointerId) return;
        RequestHoverAt(e);
    }

    private void Plot_PointerReleased(object sender, PointerRoutedEventArgs e)
    {
        if (Selector.Release(e, out var range))
        {
            UpdateHoverVisuals();
            if (range is { } dates) RangeSelected?.Invoke(this, dates);
            return;
        }
        if (_capturedPointerId == e.Pointer.PointerId) Plot.ReleasePointerCapture(e.Pointer);
    }

    private void Plot_PointerExited(object sender, PointerRoutedEventArgs e)
    {
        if (_capturedPointerId == e.Pointer.PointerId) return; // dragging outside keeps the reading
        if (!Selector.Exit(e)) return; // captured band: the drag goes on outside
        ClearReading();
    }

    private void Plot_PointerEnded(object sender, PointerRoutedEventArgs e)
    {
        if (Selector.End(e)) UpdateHoverVisuals();
        if (_capturedPointerId != e.Pointer.PointerId) return;
        _capturedPointerId = null;
        ClearReading();
    }

    private void RequestHoverAt(PointerRoutedEventArgs e)
    {
        if (Layout is not { IsEmpty: false }) return;
        _announceReading = false;
        double x = Math.Clamp(e.GetCurrentPoint(Plot).Position.X, 0, Plot.ActualWidth);
        HoverRequested?.Invoke(this, x);
        e.Handled = true;
    }

    private void ClearReading()
    {
        _announceReading = false;
        if (Hover is not null) HoverCleared?.Invoke(this, null);
    }

    // ---------- Zoom: double-click, wheel, characters ----------

    private void Plot_DoubleTapped(object sender, DoubleTappedRoutedEventArgs e)
    {
        if (e.PointerDeviceType != PointerDeviceType.Mouse) return;
        if (RequestZoom(PlotZoomCommand.Reset)) e.Handled = true;
    }

    private void Plot_PointerWheelChanged(object sender, PointerRoutedEventArgs e)
    {
        // Plain wheel: not handled, the page keeps scrolling.
        int step = PlotZoomInput.WheelStep(e.GetCurrentPoint(Plot).Properties.MouseWheelDelta, e.KeyModifiers);
        if (step == 0 || RangeStepRequested is null) return;
        RangeStepRequested.Invoke(this, step);
        e.Handled = true;
    }

    private void OnCharacterReceived(UIElement sender, CharacterReceivedRoutedEventArgs e)
    {
        if (RequestZoom(PlotZoomInput.FromCharacter(e.Character))) e.Handled = true;
    }

    /// <summary>Asks the owner for a zoom command; true when it ran.</summary>
    private bool RequestZoom(PlotZoomCommand command)
    {
        if (command == PlotZoomCommand.None || ZoomRequested is null) return false;
        var args = new PlotZoomRequestedEventArgs(command);
        ZoomRequested.Invoke(this, args);
        return args.Handled;
    }

    // ---------- Keyboard ----------

    protected override void OnKeyDown(KeyRoutedEventArgs e)
    {
        if (Layout is { IsEmpty: false } layout)
        {
            switch (e.Key)
            {
                case VirtualKey.Left:
                    AnnounceNextReading();
                    HoverStep?.Invoke(this, -1);
                    e.Handled = true;
                    break;
                case VirtualKey.Right:
                    AnnounceNextReading();
                    HoverStep?.Invoke(this, 1);
                    e.Handled = true;
                    break;
                case VirtualKey.Home:
                    AnnounceNextReading();
                    HoverRequested?.Invoke(this, layout.Columns[0].X);
                    e.Handled = true;
                    break;
                case VirtualKey.End:
                    AnnounceNextReading();
                    HoverRequested?.Invoke(this, layout.Columns[^1].X);
                    e.Handled = true;
                    break;
            }
        }
        // Esc drops the band, else clears the reading, else resets the zoom; handled only if one happened.
        if (e.Key == VirtualKey.Escape) e.Handled = HandleEscape();
        if (!e.Handled) base.OnKeyDown(e);
    }

    private bool HandleEscape()
    {
        if (Selector.Cancel())
        {
            UpdateHoverVisuals();
            return true;
        }
        if (Hover is not null)
        {
            _announceReading = false;
            HoverCleared?.Invoke(this, null);
            return true;
        }
        return RequestZoom(PlotZoomCommand.Reset);
    }

    /// <summary>The reading produced by this keyboard step is announced (x:Bind updates HoverText synchronously).</summary>
    private void AnnounceNextReading()
    {
        _announceReading = true;
        DispatcherQueue.TryEnqueue(Microsoft.UI.Dispatching.DispatcherQueuePriority.Low, () => _announceReading = false);
    }

    /// <summary>Announces keyboard steps only (mouse hover would flood the screen reader).</summary>
    private void AnnounceReadingIfStepped(string text)
    {
        if (!_announceReading || text.Length == 0 || FocusState == FocusState.Unfocused) return;
        _announceReading = false;
        FrameworkElementAutomationPeer.FromElement(this)?.RaiseNotificationEvent(
            AutomationNotificationKind.ActionCompleted,
            AutomationNotificationProcessing.MostRecent,
            text,
            "ComparisonChartReading");
    }

    protected override void OnLostFocus(RoutedEventArgs e)
    {
        base.OnLostFocus(e);
        // A mouse still over the chart keeps its reading; keyboard / touch readings end with the focus.
        if (_capturedPointerId is null && !_pointerOver) ClearReading();
    }

    protected override void OnPointerEntered(PointerRoutedEventArgs e)
    {
        base.OnPointerEntered(e);
        _pointerOver = true;
    }

    protected override void OnPointerExited(PointerRoutedEventArgs e)
    {
        base.OnPointerExited(e);
        _pointerOver = false;
    }
}
