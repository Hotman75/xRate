using xRate.Core.History;

namespace xRate.Core.Charting;

/// <summary>
/// Projects a rate series into chart coordinates: X by date (weekend gaps keep their width), Y between min and max
/// widened by a value margin, curve smoothed like the reference design (k = 0.18), filled area and axis ticks.
/// Pure code, no UI dependency.
/// </summary>
public static class ChartGeometry
{
    /// <summary>Default value margin: the Y range is widened by 8 % of (max - min) above and below.</summary>
    public const double DefaultValueMargin = 0.08;

    /// <summary>Half height of the Y range for a flat series, relative to its value (± 1 %).</summary>
    private const double FlatRangeRatio = 0.01;

    /// <summary>Builds the layout of <paramref name="points"/> on a <paramref name="width"/> x <paramref name="height"/> surface.</summary>
    /// <param name="points">Series; NaN, infinite and ≤ 0 rates are ignored, unsorted input is sorted, duplicate dates keep the last point.</param>
    /// <param name="width">Surface width in pixels.</param>
    /// <param name="height">Surface height in pixels; the filled area closes down to it.</param>
    /// <param name="padding">Margins of the plot area.</param>
    /// <param name="valueMargin">Fraction of (max - min) added above and below (0 = curve touches the padding, like the prototype).</param>
    /// <returns>An empty layout when there is no valid point or no room to draw.</returns>
    public static ChartLayout Build(
        IReadOnlyList<RatePoint> points,
        double width,
        double height,
        ChartPadding padding,
        double valueMargin = DefaultValueMargin)
    {
        ArgumentNullException.ThrowIfNull(points);
        if (!double.IsFinite(valueMargin) || valueMargin < 0)
            throw new ArgumentOutOfRangeException(nameof(valueMargin), valueMargin, "Must be a finite value >= 0.");

        double plotWidth = width - padding.Left - padding.Right;
        double plotHeight = height - padding.Top - padding.Bottom;
        if (!double.IsFinite(width) || !double.IsFinite(height) || !(plotWidth > 0) || !(plotHeight > 0))
            return ChartLayout.Empty(width, height);

        var valid = SeriesSanitizer.Clean(points);
        if (valid.Count == 0)
            return ChartLayout.Empty(width, height);

        double min = double.MaxValue, max = double.MinValue;
        foreach (var (_, p) in valid)
        {
            min = Math.Min(min, p.Rate);
            max = Math.Max(max, p.Rate);
        }
        var (low, high) = ValueRange(min, max, valueMargin);

        double ProjectY(double rate) => padding.Top + (1 - (rate - low) / (high - low)) * plotHeight;

        int firstDay = valid[0].Point.Date.DayNumber;
        int span = valid[^1].Point.Date.DayNumber - firstDay;
        double ProjectX(DateOnly date) => span == 0
            ? padding.Left + plotWidth / 2
            : padding.Left + (double)(date.DayNumber - firstDay) / span * plotWidth;

        var samples = new ChartSample[valid.Count];
        for (int i = 0; i < valid.Count; i++)
        {
            var (source, p) = valid[i];
            samples[i] = new ChartSample(source, p.Date, p.Rate, new ChartPoint(ProjectX(p.Date), ProjectY(p.Rate)));
        }

        // A single point is drawn as a flat line across the plot, the reading point stays centered.
        IReadOnlyList<ChartPoint> line = samples.Length == 1
            ? [new ChartPoint(padding.Left, samples[0].Position.Y), new ChartPoint(padding.Left + plotWidth, samples[0].Position.Y)]
            : Array.ConvertAll(samples, s => s.Position);

        var path = new ChartPath(line, BezierSmoother.Smooth(line), min, max);

        var (tickValues, decimals) = NiceValueTicks.Compute(low, high);
        var valueTicks = tickValues.ConvertAll(v => new ChartValueTick(v, ProjectY(v)));
        var dateTicks = DateTickPicker.Pick(samples).ConvertAll(i => new ChartDateTick(samples[i].Date, samples[i].Position.X));

        return new ChartLayout(width, height, path, samples, height, low, high, valueTicks, decimals, dateTicks);
    }

    /// <summary>Visible value range: [min, max] widened by the margin; a flat series is centered in a ± 1 % range.</summary>
    internal static (double Low, double High) ValueRange(double min, double max, double valueMargin)
    {
        double range = max - min;
        if (range > 0)
            return (min - range * valueMargin, max + range * valueMargin);
        double half = Math.Abs(min) * FlatRangeRatio;
        if (half == 0) half = 1;
        return (min - half, max + half);
    }
}
