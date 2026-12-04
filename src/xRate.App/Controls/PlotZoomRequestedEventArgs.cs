namespace xRate.App.Controls;

/// <summary>
/// Zoom command asked by a chart (« + » « - » « 0 », double-click, Esc). The owner runs it when possible and sets
/// <see cref="Handled"/>, so the chart marks the key as handled only when something happened (phase 11 §3.3).
/// </summary>
public sealed class PlotZoomRequestedEventArgs
{
    public PlotZoomRequestedEventArgs(PlotZoomCommand command)
    {
        Command = command;
    }

    /// <summary>Command asked.</summary>
    public PlotZoomCommand Command { get; }

    /// <summary>Set by the owner when the command ran (or will run): the input is consumed.</summary>
    public bool Handled { get; set; }
}
