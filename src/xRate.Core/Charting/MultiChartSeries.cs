namespace xRate.Core.Charting;

/// <summary>Geometry of one Compare series (stroke only, no area).</summary>
/// <param name="Index">Index of the series in the list given to <see cref="MultiChartGeometry.Build"/> (color = rank).</param>
/// <param name="Path">Smoothed curve; <see cref="ChartPath.Min"/> and <see cref="ChartPath.Max"/> are percents.</param>
/// <param name="Samples">Valid points sorted by date, with their positions.</param>
/// <param name="StartsLate">
/// True when the series starts more than <see cref="MultiChartGeometry.LateStartDays"/> days after the first date of the
/// chart (drawn from its own date, chip "from Mar 2021").
/// </param>
public sealed record MultiChartSeries(int Index, ChartPath Path, IReadOnlyList<MultiChartSample> Samples, bool StartsLate)
{
    /// <summary>True when the series has nothing to draw (no data, unavailable).</summary>
    public bool IsEmpty => Samples.Count == 0;

    /// <summary>Date of the first point, or null when empty.</summary>
    public DateOnly? FirstDate => Samples.Count == 0 ? null : Samples[0].Date;

    /// <summary>Change over the window in percent (last point), or null when empty.</summary>
    public double? Change => Samples.Count == 0 ? null : Samples[^1].Percent;

    /// <summary>Series without data.</summary>
    public static MultiChartSeries Empty(int index) => new(index, new ChartPath([], [], 0, 0), [], false);
}
