using System;
using Microsoft.UI.Xaml.Media;
using Windows.Foundation;
using xRate.Core.Charting;

namespace xRate.App.Charting;

/// <summary>
/// Turns the curve computed by xRate.Core.Charting (<see cref="ChartPath"/>, <see cref="ChartLayout"/>) into a
/// <see cref="PathGeometry"/> built in code (no XamlReader, no path mini-language parsing: trim and AOT safe).
/// Same figures as <see cref="ChartPathMarkup"/>. An empty path gives an empty geometry (nothing drawn).
/// A new geometry is returned on every call (a geometry belongs to a single Path). UI thread only.
/// </summary>
public static class PathGeometryBuilder
{
    /// <summary>Open, unfilled figure of the curve (stroke).</summary>
    public static PathGeometry Line(ChartPath path)
    {
        ArgumentNullException.ThrowIfNull(path);
        var geometry = new PathGeometry();
        if (path.Line.Count == 0) return geometry;

        var figure = StartFigure(path, isClosed: false);
        geometry.Figures.Add(figure);
        return geometry;
    }

    /// <summary>
    /// Phase 11 (Compare chart): same as <see cref="Line"/>, but a one-point series gets a zero-length segment to that
    /// point, drawn as a dot by the Round line caps of the stroke (otherwise nothing would be drawn). The single chart
    /// and the sparklines keep <see cref="Line"/>.
    /// </summary>
    public static PathGeometry LineOrDot(ChartPath path)
    {
        var geometry = Line(path);
        if (path.Line.Count == 1 && geometry.Figures.Count == 1 && geometry.Figures[0].Segments.Count == 0)
            geometry.Figures[0].Segments.Add(new LineSegment { Point = ToPoint(path.Line[0]) });
        return geometry;
    }

    /// <summary>Closed, filled figure of the area: curve, down to the baseline, back to the start.</summary>
    public static PathGeometry Area(ChartLayout layout)
    {
        ArgumentNullException.ThrowIfNull(layout);
        var geometry = new PathGeometry();
        if (layout.Path.Line.Count == 0) return geometry;

        var figure = StartFigure(layout.Path, isClosed: true);
        foreach (var p in layout.AreaClosing)
            figure.Segments.Add(new LineSegment { Point = ToPoint(p) });
        geometry.Figures.Add(figure);
        return geometry;
    }

    private static PathFigure StartFigure(ChartPath path, bool isClosed)
    {
        var figure = new PathFigure
        {
            StartPoint = ToPoint(path.Line[0]),
            IsClosed = isClosed,
            IsFilled = isClosed,
        };
        foreach (var (c1, c2, end) in path.Beziers)
        {
            figure.Segments.Add(new BezierSegment
            {
                Point1 = ToPoint(c1),
                Point2 = ToPoint(c2),
                Point3 = ToPoint(end),
            });
        }
        return figure;
    }

    private static Point ToPoint(ChartPoint p) => new(p.X, p.Y);
}
