namespace xRate.Core.Settings;

/// <summary>Usage counters for the one-time rating prompt.</summary>
public sealed class RatingState
{
    public int ConversionCount { get; set; }

    /// <summary>Number of distinct days the app was used.</summary>
    public int ActiveDays { get; set; }

    /// <summary>When the prompt was shown (UTC); null = never shown.</summary>
    public DateTime? PromptedUtc { get; set; }

    /// <summary>Last day counted in <see cref="ActiveDays"/>.</summary>
    public DateOnly? LastActiveDay { get; set; }
}
