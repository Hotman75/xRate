namespace xRate.Core.Charting;

/// <summary>Geometry of a curve, ready to be turned into a XAML Path.</summary>
/// <param name="Line">Projected points (polyline, also used for hover hit-testing).</param>
/// <param name="Beziers">Smoothed cubic segments starting at <c>Line[0]</c>: control points C1, C2 and end point.</param>
/// <param name="Min">Lowest rate of the series.</param>
/// <param name="Max">Highest rate of the series.</param>
public sealed record ChartPath(
    IReadOnlyList<ChartPoint> Line,
    IReadOnlyList<(ChartPoint C1, ChartPoint C2, ChartPoint End)> Beziers,
    double Min,
    double Max);
