namespace xRate.Core.Charting;

/// <summary>Inner margins of the plot area, in pixels.</summary>
/// <param name="Left">Space left of the first point.</param>
/// <param name="Top">Space above the highest value (room for the hover badge).</param>
/// <param name="Right">Space right of the last point.</param>
/// <param name="Bottom">Space below the lowest value.</param>
public readonly record struct ChartPadding(double Left, double Top, double Right, double Bottom)
{
    /// <summary>No margin.</summary>
    public static ChartPadding None => default;

    /// <summary>Margins of the validated prototype history chart (top 34, bottom 6).</summary>
    public static ChartPadding HistoryChart => new(0, 34, 0, 6);
}
