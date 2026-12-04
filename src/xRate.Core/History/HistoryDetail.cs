namespace xRate.Core.History;

/// <summary>Detail of a series returned by <see cref="IHistoryRangeService.GetRangeAsync"/>.</summary>
public enum HistoryDetail
{
    /// <summary>Series for drawing (downsampled like <see cref="IHistoryService.GetSeriesAsync"/>).</summary>
    Chart,

    /// <summary>Complete series (statistics, CSV export), never downsampled.</summary>
    Full,
}
