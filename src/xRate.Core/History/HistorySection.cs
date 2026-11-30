using System.Text.Json.Serialization;

namespace xRate.Core.History;

/// <summary>
/// Cached series of one granularity (daily or monthly) with the contiguous date range already requested.
/// The covered range is tracked separately from the points so that gaps (weekends, currencies published
/// late) are not downloaded again.
/// </summary>
internal sealed class HistorySection
{
    /// <summary>First date of the contiguous range already downloaded.</summary>
    [JsonPropertyName("from")]
    public DateOnly CoveredFrom { get; set; }

    /// <summary>Last date (the <c>to</c> parameter) of the contiguous range already downloaded.</summary>
    [JsonPropertyName("to")]
    public DateOnly CoveredTo { get; set; }

    /// <summary>Time of the last download reaching the end of the range (UTC).</summary>
    [JsonPropertyName("fetchedAtUtc")]
    public DateTimeOffset FetchedAtUtc { get; set; }

    /// <summary>Points sorted by ascending date, one per date.</summary>
    [JsonPropertyName("points")]
    public List<HistoryPointDto> Points { get; set; } = [];

    /// <summary>Date of the last point, or null without points.</summary>
    [JsonIgnore]
    public DateOnly? LastPointDate => Points.Count == 0 ? null : Points[^1].Date;

    public List<RatePoint> ToRatePoints() => Points.ConvertAll(p => new RatePoint(p.Date, p.Rate));
}
