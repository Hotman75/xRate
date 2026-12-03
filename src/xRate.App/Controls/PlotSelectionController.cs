using System;
using Microsoft.UI.Input;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Input;
using xRate.Core.Helpers;
using xRate.Presentation.Formatting;

namespace xRate.App.Controls;

/// <summary>
/// Mouse selection band of a chart plot area (phase 11 §3.3), shared by HistoryChart and ComparisonChart: drives
/// <see cref="PlotRangeSelection"/> from the pointer events of the plot, captures the pointer once the threshold is
/// crossed (not before: under it the hover reading is unchanged), shows the band and its « 12 Nov – 3 Dec » bubble in a
/// <see cref="SelectionLayer"/>, and gives the dates under the band on release. UI thread only.
/// </summary>
internal sealed class PlotSelectionController
{
    private readonly FrameworkElement _plot;
    private readonly SelectionLayer _layer;
    private readonly Func<double, DateOnly?> _dateAt;
    private readonly double _bandTop;
    private readonly PlotRangeSelection _selection = new();
    private bool _captured;

    /// <param name="plot">Plot area receiving the pointer events (coordinates of the geometry).</param>
    /// <param name="layer">Band drawn over the plot.</param>
    /// <param name="dateAt">Date of the point nearest to an X of the plot; null without curve.</param>
    /// <param name="bandTop">Top of the band (the bubble sits above it).</param>
    public PlotSelectionController(FrameworkElement plot, SelectionLayer layer, Func<double, DateOnly?> dateAt, double bandTop)
    {
        _plot = plot ?? throw new ArgumentNullException(nameof(plot));
        _layer = layer ?? throw new ArgumentNullException(nameof(layer));
        _dateAt = dateAt ?? throw new ArgumentNullException(nameof(dateAt));
        _bandTop = bandTop;
    }

    /// <summary>The band is shown (the owner hides its reading meanwhile).</summary>
    public bool IsSelecting => _selection.IsSelecting;

    /// <summary>
    /// Pointer pressed on the plot: a left mouse button arms the band when <paramref name="canSelect"/> (curve drawn).
    /// True when armed (the owner may take the keyboard focus).
    /// </summary>
    public bool Press(PointerRoutedEventArgs e, bool canSelect)
    {
        var point = e.GetCurrentPoint(_plot);
        bool mouseLeft = canSelect
            && e.Pointer.PointerDeviceType == PointerDeviceType.Mouse
            && point.Properties.IsLeftButtonPressed;
        return _selection.Press(e.Pointer.PointerId, mouseLeft, point.Position.X, _plot.ActualWidth) == PlotSelectionStep.Pending;
    }

    /// <summary>
    /// Pointer moved: <see cref="PlotSelectionStep.Started"/> (band just shown, reading to hide),
    /// <see cref="PlotSelectionStep.Moved"/> (band moved), otherwise the move keeps its usual meaning.
    /// </summary>
    public PlotSelectionStep Move(PointerRoutedEventArgs e)
    {
        if (_selection.PointerId != e.Pointer.PointerId) return PlotSelectionStep.None;
        var step = _selection.Move(e.Pointer.PointerId, e.GetCurrentPoint(_plot).Position.X, _plot.ActualWidth);
        if (step == PlotSelectionStep.Started) _captured = _plot.CapturePointer(e.Pointer);
        if (step is PlotSelectionStep.Started or PlotSelectionStep.Moved)
        {
            ShowBand();
            e.Handled = true;
        }
        return step;
    }

    /// <summary>
    /// Pointer released: true when it ended a shown band (the owner restores its reading); <paramref name="range"/> holds
    /// the dates under a committed band, null when the band was dropped.
    /// </summary>
    public bool Release(PointerRoutedEventArgs e, out PlotDateRange? range)
    {
        range = null;
        if (_selection.PointerId != e.Pointer.PointerId) return false;
        bool wasSelecting = _selection.IsSelecting;
        var step = _selection.Release(e.Pointer.PointerId, e.GetCurrentPoint(_plot).Position.X, _plot.ActualWidth);
        if (!wasSelecting) return false;

        if (step == PlotSelectionStep.Committed) range = DatesUnder(_selection.BandStart, _selection.BandEnd);
        EndBand();
        e.Handled = true;
        return true;
    }

    /// <summary>Pointer canceled or capture lost for the pointer of the selection: drops it. True when a band was shown.</summary>
    public bool End(PointerRoutedEventArgs e) => _selection.PointerId == e.Pointer.PointerId && Cancel();

    /// <summary>
    /// Pointer left the plot: a press under the threshold ends (no capture yet). False while the band owns the pointer
    /// (captured: the drag continues outside).
    /// </summary>
    public bool Exit(PointerRoutedEventArgs e)
    {
        if (_selection.IsSelecting && _selection.PointerId == e.Pointer.PointerId) return false;
        Cancel();
        return true;
    }

    /// <summary>Esc or end of the pointer: drops the band (or a pending press). True when a shown band was dropped.</summary>
    public bool Cancel()
    {
        bool wasSelecting = _selection.Cancel() == PlotSelectionStep.Canceled;
        if (wasSelecting) EndBand();
        return wasSelecting;
    }

    private void ShowBand()
    {
        double start = _selection.BandStart, end = _selection.BandEnd;
        string text = DatesUnder(start, end) is { } range
            ? ChartTextFormatter.SelectionSpan(range.From, range.To, UserCulture.Current)
            : string.Empty;
        _layer.Show(start, end, _bandTop, _plot.ActualHeight, _plot.ActualWidth, text);
    }

    private void EndBand()
    {
        _layer.Hide();
        if (!_captured) return;
        _captured = false; // before the release: its CaptureLost comes back through End
        _plot.ReleasePointerCaptures();
    }

    private PlotDateRange? DatesUnder(double start, double end) =>
        _dateAt(start) is { } a && _dateAt(end) is { } b ? new PlotDateRange(a, b) : null;
}
