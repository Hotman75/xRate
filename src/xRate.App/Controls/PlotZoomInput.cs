using System;
using Windows.System;

namespace xRate.App.Controls;

/// <summary>Zoom command asked by a chart (keyboard, double-click, Esc); the card forwards it to ChartViewModel.</summary>
public enum PlotZoomCommand
{
    /// <summary>No command.</summary>
    None,

    /// <summary>« + » / « = »: window halved around the point read (ZoomInCommand).</summary>
    ZoomIn,

    /// <summary>« - »: window doubled (ZoomOutCommand).</summary>
    ZoomOut,

    /// <summary>« 0 », double-click, Esc without reading: back to the range shown before the zoom (ResetZoomCommand).</summary>
    Reset,
}

/// <summary>Dates under a released selection band (any order is accepted by ChartViewModel.ZoomToDatesAsync).</summary>
/// <param name="From">Date under the left edge.</param>
/// <param name="To">Date under the right edge.</param>
public readonly record struct PlotDateRange(DateOnly From, DateOnly To);

/// <summary>
/// Keyboard and wheel mapping of the chart zoom (phase 11 §3.3), shared by HistoryChart and ComparisonChart.
/// Characters come from CharacterReceived (layout independent: « + » on any keyboard, numeric keypad included).
/// </summary>
internal static class PlotZoomInput
{
    /// <summary>« + » or « = » zoom in, « - » zoom out, « 0 » reset; anything else is not a zoom key.</summary>
    public static PlotZoomCommand FromCharacter(char character) => character switch
    {
        '+' or '=' => PlotZoomCommand.ZoomIn,
        '-' => PlotZoomCommand.ZoomOut,
        '0' => PlotZoomCommand.Reset,
        _ => PlotZoomCommand.None,
    };

    /// <summary>
    /// Ctrl+wheel step through the preset ranges: wheel forward (positive delta) = shorter range (-1), backward = longer
    /// (+1); 0 without Ctrl or without delta (plain wheel is never intercepted).
    /// </summary>
    public static int WheelStep(int delta, VirtualKeyModifiers modifiers)
    {
        if ((modifiers & VirtualKeyModifiers.Control) == 0 || delta == 0) return 0;
        return delta > 0 ? -1 : 1;
    }
}
