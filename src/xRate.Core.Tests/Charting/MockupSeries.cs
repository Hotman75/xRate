using xRate.Core.Charting;
using xRate.Core.History;

namespace xRate.Core.Tests.Charting;

/// <summary>
/// Reference data of the mockups: EUR→USD 1 month (XR.eurusdMonth() in docs/maquettes/src/lib.js) and the path
/// produced by lib.js (XR.project(data, 392, 150, 34, 6) + XR.smoothPath), plus a port of the prototype algorithm
/// (prototypes/VisualProto/Charting/CurveGeometry.cs) without WinUI.
/// </summary>
internal static class MockupSeries
{
    public const double Width = 392, Height = 150, PadTop = 34, PadBottom = 6;

    public static readonly DateOnly Start = new(2026, 10, 30); // index 13 = 12 Nov.

    public static readonly double[] EurUsdMonth =
    [
        1.0925, 1.092359443242941, 1.092574296220299, 1.093349944862374, 1.094189156333811, 1.0947662285215802,
        1.095070809613164, 1.0949972290715966, 1.0947457330768828, 1.0946961835385616, 1.0947146694016094,
        1.0944288709455503, 1.0941194126993468, 1.0942, 1.0938333112481, 1.0933015242629354, 1.0927507204216989,
        1.092291928433933, 1.091892588791017, 1.0916494504693481, 1.0918030937922585, 1.0924220763498245,
        1.0932448791403842, 1.093790879497906, 1.094067285394388, 1.0943825924426096, 1.0948870924207887,
        1.0956940553581525, 1.0965001569946968, 1.0969,
    ];

    /// <summary>Output of lib.js smoothPath for the series above (coordinates rounded with toFixed(2)).</summary>
    public const string LibJsPath =
        "M0.00,126.18 C2.43,126.71 8.65,129.41 13.52,129.13 C18.38,128.85 22.17,128.36 27.03,124.62 C31.90,120.89 35.69,114.46 40.55,108.37 " +
        "C45.42,102.28 49.20,96.13 54.07,90.79 C58.94,85.45 62.72,82.03 67.59,78.70 C72.45,75.38 76.24,73.19 81.10,72.32 " +
        "C85.97,71.45 89.75,72.64 94.62,73.86 C99.49,75.09 103.27,78.00 108.14,79.13 C113.00,80.27 116.79,80.05 121.66,80.17 " +
        "C126.52,80.29 130.31,78.78 135.17,79.78 C140.04,80.79 143.82,83.53 148.69,85.77 C153.56,88.02 157.34,91.39 162.21,92.25 " +
        "C167.07,93.12 170.86,89.49 175.72,90.57 C180.59,91.64 184.38,94.86 189.24,98.25 C194.11,101.64 197.89,105.31 202.76,109.39 " +
        "C207.62,113.47 211.41,117.12 216.28,120.93 C221.14,124.74 224.93,127.30 229.79,130.54 C234.66,133.78 238.44,136.48 243.31,138.91 " +
        "C248.18,141.33 251.96,143.66 256.83,144.00 C261.69,144.34 265.48,143.69 270.34,140.78 C275.21,137.87 279.00,133.25 283.86,127.81 " +
        "C288.73,122.38 292.51,115.74 297.38,110.58 C302.25,105.41 306.03,102.24 310.90,99.14 C315.76,96.04 319.55,95.58 324.41,93.35 " +
        "C329.28,91.11 333.06,89.83 337.93,86.74 C342.80,83.65 346.58,81.12 351.45,76.17 C356.31,71.23 360.10,65.35 364.97,59.26 " +
        "C369.83,53.18 373.62,46.92 378.48,42.38 C383.35,37.83 389.57,35.51 392.00,34.00";

    /// <summary>Daily points starting at <see cref="Start"/>.</summary>
    public static RatePoint[] Daily(IReadOnlyList<double> values, DateOnly? start = null)
    {
        var first = start ?? Start;
        var points = new RatePoint[values.Count];
        for (int i = 0; i < values.Count; i++) points[i] = new RatePoint(first.AddDays(i), values[i]);
        return points;
    }

    /// <summary>Port of CurveGeometry.Project (projection by index).</summary>
    public static ChartPoint[] PrototypeProject(IReadOnlyList<double> data, double width, double height, double padTop, double padBottom)
    {
        double min = data.Min(), max = data.Max();
        double range = max - min == 0 ? 1 : max - min;
        var pts = new ChartPoint[data.Count];
        for (int i = 0; i < data.Count; i++)
        {
            pts[i] = new ChartPoint(
                (double)i / (data.Count - 1) * width,
                padTop + (1 - (data[i] - min) / range) * (height - padTop - padBottom));
        }
        return pts;
    }

    /// <summary>Port of CurveGeometry.Build (Bézier segments, k = 0.18).</summary>
    public static (ChartPoint C1, ChartPoint C2, ChartPoint End)[] PrototypeBeziers(ChartPoint[] pts)
    {
        const double k = 0.18;
        var segments = new (ChartPoint, ChartPoint, ChartPoint)[pts.Length - 1];
        for (int i = 0; i < pts.Length - 1; i++)
        {
            ChartPoint p0 = i > 0 ? pts[i - 1] : pts[i], p1 = pts[i], p2 = pts[i + 1];
            ChartPoint p3 = i + 2 < pts.Length ? pts[i + 2] : p2;
            segments[i] = (
                new ChartPoint(p1.X + (p2.X - p0.X) * k, p1.Y + (p2.Y - p0.Y) * k),
                new ChartPoint(p2.X - (p3.X - p1.X) * k, p2.Y - (p3.Y - p1.Y) * k),
                p2);
        }
        return segments;
    }

    /// <summary>All numbers of an SVG path string, in order.</summary>
    public static double[] Numbers(string path) =>
        [.. path.Split([' ', ',', 'M', 'C', 'L', 'Z'], StringSplitOptions.RemoveEmptyEntries)
            .Select(s => double.Parse(s, System.Globalization.CultureInfo.InvariantCulture))];
}
