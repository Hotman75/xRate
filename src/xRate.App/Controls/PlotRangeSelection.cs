using System;

namespace xRate.App.Controls;

/// <summary>What the chart does after a pointer input given to <see cref="PlotRangeSelection"/>.</summary>
internal enum PlotSelectionStep
{
    /// <summary>Nothing for the selection: the input keeps its usual meaning (hover reading).</summary>
    None,

    /// <summary>Pressed, threshold not reached yet: the reading follows the pointer as before.</summary>
    Pending,

    /// <summary>Threshold crossed: capture the pointer, hide the reading, show the band.</summary>
    Started,

    /// <summary>The band moved.</summary>
    Moved,

    /// <summary>Released after a drag: zoom to the band (<see cref="PlotRangeSelection.BandStart"/> – <see cref="PlotRangeSelection.BandEnd"/>).</summary>
    Committed,

    /// <summary>Band abandoned (Esc, capture lost, released without width): hide it, nothing else.</summary>
    Canceled,
}

/// <summary>
/// Pure state machine of the zoom selection band (phase 11 §3.3), shared by HistoryChart and ComparisonChart: left mouse
/// press, then a horizontal move of more than <see cref="Threshold"/> px starts the band (the caller captures the pointer
/// only then; under the threshold the hover reading is unchanged), release commits it. Touch and pen never select (their
/// press-and-drag stays the reading). Positions are X in plot coordinates, clamped to [0, width]. No WinUI dependency.
/// </summary>
internal sealed class PlotRangeSelection
{
    /// <summary>Horizontal move (px) after which a press becomes a selection.</summary>
    public const double Threshold = 6;

    private uint? _pointerId;
    private double _anchor;
    private double _current;

    /// <summary>A press waits for the threshold.</summary>
    public bool IsPending => _pointerId is not null && !IsSelecting;

    /// <summary>The band is shown.</summary>
    public bool IsSelecting { get; private set; }

    /// <summary>Pointer that owns the selection (pressed mouse), or null.</summary>
    public uint? PointerId => _pointerId;

    /// <summary>Left edge of the band (smallest X).</summary>
    public double BandStart => Math.Min(_anchor, _current);

    /// <summary>Right edge of the band (largest X).</summary>
    public double BandEnd => Math.Max(_anchor, _current);

    /// <summary>
    /// Pointer pressed at <paramref name="x"/>. Only a left mouse button arms the selection; anything else resets it and
    /// returns <see cref="PlotSelectionStep.None"/>.
    /// </summary>
    public PlotSelectionStep Press(uint pointerId, bool isMouseLeftButton, double x, double width)
    {
        Reset();
        if (!isMouseLeftButton || !(width > 0)) return PlotSelectionStep.None;
        _pointerId = pointerId;
        _anchor = _current = Clamp(x, width);
        return PlotSelectionStep.Pending;
    }

    /// <summary>Pointer moved to <paramref name="x"/>.</summary>
    public PlotSelectionStep Move(uint pointerId, double x, double width)
    {
        if (_pointerId != pointerId) return PlotSelectionStep.None;
        _current = Clamp(x, width);
        if (IsSelecting) return PlotSelectionStep.Moved;
        if (Math.Abs(_current - _anchor) <= Threshold) return PlotSelectionStep.Pending;
        IsSelecting = true;
        return PlotSelectionStep.Started;
    }

    /// <summary>Pointer released at <paramref name="x"/>: commits a band wider than the threshold, otherwise ends quietly.</summary>
    public PlotSelectionStep Release(uint pointerId, double x, double width)
    {
        if (_pointerId != pointerId) return PlotSelectionStep.None;
        bool selecting = IsSelecting;
        _current = Clamp(x, width);
        bool wide = BandEnd - BandStart > Threshold;
        if (!selecting)
        {
            Reset();
            return PlotSelectionStep.None;
        }
        IsSelecting = false;
        _pointerId = null;
        return wide ? PlotSelectionStep.Committed : PlotSelectionStep.Canceled;
    }

    /// <summary>Esc, capture lost, pointer canceled: the band (or the pending press) is dropped.</summary>
    public PlotSelectionStep Cancel()
    {
        bool selecting = IsSelecting;
        Reset();
        return selecting ? PlotSelectionStep.Canceled : PlotSelectionStep.None;
    }

    private void Reset()
    {
        _pointerId = null;
        IsSelecting = false;
    }

    private static double Clamp(double x, double width) =>
        double.IsFinite(x) ? Math.Clamp(x, 0, Math.Max(0, width)) : 0;
}
