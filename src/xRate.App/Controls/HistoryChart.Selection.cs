using System;
using Microsoft.UI.Input;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Input;
using Windows.Foundation;
using xRate.Core.Charting;

namespace xRate.App.Controls;

/// <summary>
/// Zoom inputs of <see cref="HistoryChart"/> (phase 11 §3.3): mouse selection band (<see cref="PlotSelectionController"/>),
/// double-click, Ctrl+wheel and « + » « - » « 0 » characters. The chart only asks; the view forwards
/// <see cref="RangeSelected"/> to ChartViewModel.ZoomToDatesAsync, <see cref="ZoomRequested"/> to the zoom commands
/// and <see cref="RangeStepRequested"/> to StepRange (the ViewModel announces the result).
/// </summary>
public sealed partial class HistoryChart
{
    private PlotSelectionController? _selection;

    /// <summary>Selection band released: dates under its edges (forward to ChartViewModel.ZoomToDatesAsync).</summary>
    public event TypedEventHandler<HistoryChart, PlotDateRange>? RangeSelected;

    /// <summary>Zoom command (« + » « - » « 0 », double-click, Esc without reading); set Handled when it ran.</summary>
    public event TypedEventHandler<HistoryChart, PlotZoomRequestedEventArgs>? ZoomRequested;

    /// <summary>Ctrl+wheel: +1 next longer preset range, -1 next shorter (forward to ChartViewModel.StepRange).</summary>
    public event TypedEventHandler<HistoryChart, int>? RangeStepRequested;

    /// <summary>
    /// The reading shown is the resting one placed by the view on the last point (not asked by the user): Esc then
    /// resets the zoom instead of clearing it. Set by the view.
    /// </summary>
    public bool IsReadingAtRest { get; set; }

    private PlotSelectionController Selector =>
        _selection ??= new PlotSelectionController(Plot, Selection, DateAt, HoverTop);

    /// <summary>The selection band is shown (the reading is hidden meanwhile).</summary>
    private bool IsSelectingRange => _selection?.IsSelecting == true;

    private DateOnly? DateAt(double x) =>
        Layout is { IsEmpty: false } layout && ChartHitTester.Nearest(layout, x) is { } hit ? hit.Sample.Date : null;

    /// <summary>Mouse press: arms the band (left button over a drawn curve) and takes the focus for « + » « - » « 0 » Esc.</summary>
    private void SelectionPressed(PointerRoutedEventArgs e)
    {
        if (Selector.Press(e, Layout is { IsEmpty: false })) Focus(FocusState.Pointer);
    }

    /// <summary>Pointer moved: true when the band owns the move (no reading for it).</summary>
    private bool SelectionMoved(PointerRoutedEventArgs e)
    {
        switch (Selector.Move(e))
        {
            case PlotSelectionStep.Started:
                HoverLayer.Visibility = Visibility.Collapsed;
                return true;
            case PlotSelectionStep.Moved:
                return true;
            default:
                return false;
        }
    }

    /// <summary>Pointer released: true when it ended a band (committed or dropped).</summary>
    private bool SelectionReleased(PointerRoutedEventArgs e)
    {
        if (!Selector.Release(e, out var range)) return false;
        UpdateHoverVisuals();
        if (range is { } dates) RangeSelected?.Invoke(this, dates);
        return true;
    }

    /// <summary>Esc: drops the band. True when a shown band was dropped.</summary>
    private bool CancelSelection()
    {
        if (!Selector.Cancel()) return false;
        UpdateHoverVisuals();
        return true;
    }

    /// <summary>Asks the owner for a zoom command; true when it ran.</summary>
    private bool RequestZoom(PlotZoomCommand command)
    {
        if (command == PlotZoomCommand.None || ZoomRequested is null) return false;
        var args = new PlotZoomRequestedEventArgs(command);
        ZoomRequested.Invoke(this, args);
        return args.Handled;
    }

    // ---------- Double-click, wheel, characters ----------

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
}
