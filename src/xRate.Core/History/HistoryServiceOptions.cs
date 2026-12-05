namespace xRate.Core.History;

/// <summary>Tuning of <see cref="HistoryService"/>.</summary>
internal sealed record HistoryServiceOptions
{
    /// <summary>Files not read for this long are deleted.</summary>
    public TimeSpan RetentionPeriod { get; init; } = TimeSpan.FromDays(90);

    /// <summary>Minimum delay between two refreshes of the end of a series (same day).</summary>
    public TimeSpan RefreshInterval { get; init; } = TimeSpan.FromHours(1);

    /// <summary>Maximum number of points returned for the chart (longer series are downsampled).</summary>
    public int MaxChartPoints { get; init; } = 200;

    /// <summary>Maximum number of points of a sparkline longer than one week (3 months, 1 year: downsampled).</summary>
    public int MaxSparklinePoints { get; init; } = 60;

    /// <summary>Daily points kept before the 1Y range start (margin for the carried-over point).</summary>
    public int DailyRetentionMarginDays { get; init; } = 31;

    /// <summary>The last-access stamp is rewritten at most once per this delay when only reading.</summary>
    public TimeSpan AccessStampInterval { get; init; } = TimeSpan.FromDays(1);
}
