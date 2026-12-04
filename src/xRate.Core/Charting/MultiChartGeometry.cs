namespace xRate.Core.Charting;

/// <summary>
/// Projects several normalized series (Compare mode, phase 11 §3.4) onto one chart: X by date over the union of the
/// dates of all series (weekend gaps keep their width), Y in percent always including the 0 line, one smoothed stroke
/// per series (k = 0.18 like <see cref="ChartGeometry"/>), no filled area. A series starting later than the others is
/// drawn from its own first date. Pure code, no UI dependency.
/// </summary>
public static class MultiChartGeometry
{
    /// <summary>Default value margin: the Y range is widened by 8 % of (high - low) above and below.</summary>
    public const double DefaultValueMargin = ChartGeometry.DefaultValueMargin;

    /// <summary>A series whose first date is more than this many days after the chart start is flagged late.</summary>
    public const int LateStartDays = 7;

    /// <summary>Half height of the Y range when every point is at 0 %, in percent.</summary>
    private const double FlatHalfRange = 1;

    /// <summary>Builds the layout of <paramref name="series"/> on a <paramref name="width"/> x <paramref name="height"/> surface.</summary>
    /// <param name="series">
    /// Normalized series (<see cref="SeriesNormalizer.Normalize"/>), one per pair; the output keeps their order. Points with a
    /// non-finite percent are ignored, unsorted input is sorted, duplicate dates keep the last point.
    /// </param>
    /// <param name="width">Surface width in pixels.</param>
    /// <param name="height">Surface height in pixels.</param>
    /// <param name="padding">Margins of the plot area.</param>
    /// <param name="valueMargin">Fraction of (high - low) added above and below.</param>
    /// <returns>An empty layout (one empty entry per series) when there is no valid point or no room to draw.</returns>
    public static MultiChartLayout Build(
        IReadOnlyList<IReadOnlyList<NormalizedPoint>> series,
        double width,
        double height,
        ChartPadding padding,
        double valueMargin = DefaultValueMargin)
    {
        ArgumentNullException.ThrowIfNull(series);
        if (!double.IsFinite(valueMargin) || valueMargin < 0)
            throw new ArgumentOutOfRangeException(nameof(valueMargin), valueMargin, "Must be a finite value >= 0.");

        double plotWidth = width - padding.Left - padding.Right;
        double plotHeight = height - padding.Top - padding.Bottom;
        if (!double.IsFinite(width) || !double.IsFinite(height) || !(plotWidth > 0) || !(plotHeight > 0))
            return MultiChartLayout.Empty(width, height, series.Count);

        var cleaned = new List<NormalizedPoint>[series.Count];
        var dates = new SortedSet<DateOnly>();
        double min = 0, max = 0;
        for (int s = 0; s < series.Count; s++)
        {
            cleaned[s] = Clean(series[s]);
            foreach (var p in cleaned[s])
            {
                dates.Add(p.Date);
                min = Math.Min(min, p.Percent);
                max = Math.Max(max, p.Percent);
            }
        }
        if (dates.Count == 0)
            return MultiChartLayout.Empty(width, height, series.Count);

        var (low, high) = ValueRange(min, max, valueMargin);
        double ProjectY(double percent) => padding.Top + (1 - (percent - low) / (high - low)) * plotHeight;

        DateOnly firstDate = dates.Min;
        int firstDay = firstDate.DayNumber;
        int span = dates.Max.DayNumber - firstDay;
        double ProjectX(DateOnly date) => span == 0
            ? padding.Left + plotWidth / 2
            : padding.Left + (double)(date.DayNumber - firstDay) / span * plotWidth;

        var columns = new List<MultiChartColumn>(dates.Count);
        foreach (var date in dates) columns.Add(new MultiChartColumn(date, ProjectX(date)));

        var output = new MultiChartSeries[series.Count];
        for (int s = 0; s < series.Count; s++)
            output[s] = BuildSeries(s, cleaned[s], ProjectX, ProjectY, padding.Left, plotWidth, span == 0, firstDate);

        var (tickValues, decimals) = NiceValueTicks.Compute(low, high);
        var valueTicks = tickValues.ConvertAll(v => new ChartValueTick(v, ProjectY(v)));

        // DateTickPicker works on samples: the union columns are passed as samples (rate and Y unused).
        var columnSamples = columns.ConvertAll(c => new ChartSample(0, c.Date, 0, new ChartPoint(c.X, 0)));
        var dateTicks = DateTickPicker.Pick(columnSamples).ConvertAll(i => new ChartDateTick(columns[i].Date, columns[i].X));

        return new MultiChartLayout(width, height, output, columns, low, high, ProjectY(0), valueTicks, decimals, dateTicks);
    }

    /// <summary>Visible percent range: always contains 0, widened by the margin; ± 1 % when every point is at 0 %.</summary>
    internal static (double Low, double High) ValueRange(double min, double max, double valueMargin)
    {
        double low = Math.Min(0, min), high = Math.Max(0, max);
        double range = high - low;
        if (range > 0)
            return (low - range * valueMargin, high + range * valueMargin);
        return (-FlatHalfRange, FlatHalfRange);
    }

    private static MultiChartSeries BuildSeries(
        int index,
        List<NormalizedPoint> points,
        Func<DateOnly, double> projectX,
        Func<double, double> projectY,
        double left,
        double plotWidth,
        bool singleDate,
        DateOnly chartStart)
    {
        if (points.Count == 0) return MultiChartSeries.Empty(index);

        var samples = new MultiChartSample[points.Count];
        double min = double.MaxValue, max = double.MinValue;
        for (int i = 0; i < points.Count; i++)
        {
            var p = points[i];
            samples[i] = new MultiChartSample(p.SourceIndex, p.Date, p.Rate, p.Percent, new ChartPoint(projectX(p.Date), projectY(p.Percent)));
            min = Math.Min(min, p.Percent);
            max = Math.Max(max, p.Percent);
        }

        // Whole chart on one date: flat line across the plot (like ChartGeometry). A lone point of a late series in a
        // wider chart stays a single point (the view draws a dot).
        IReadOnlyList<ChartPoint> line = singleDate
            ? [new ChartPoint(left, samples[0].Position.Y), new ChartPoint(left + plotWidth, samples[0].Position.Y)]
            : Array.ConvertAll(samples, s => s.Position);

        var path = new ChartPath(line, BezierSmoother.Smooth(line), min, max);
        bool late = samples[0].Date.DayNumber - chartStart.DayNumber > LateStartDays;
        return new MultiChartSeries(index, path, samples, late);
    }

    /// <summary>Finite percents only, sorted by date (stable), duplicate dates keep the last point.</summary>
    private static List<NormalizedPoint> Clean(IReadOnlyList<NormalizedPoint>? points)
    {
        var result = new List<NormalizedPoint>(points?.Count ?? 0);
        if (points is null) return result;

        var valid = points.Where(p => double.IsFinite(p.Percent)).OrderBy(p => p.Date);
        foreach (var p in valid)
        {
            if (result.Count > 0 && result[^1].Date == p.Date) result[^1] = p;
            else result.Add(p);
        }
        return result;
    }
}
