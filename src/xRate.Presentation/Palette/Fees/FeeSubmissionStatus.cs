namespace xRate.Presentation.Palette.Fees;

/// <summary>Outcome of reading the fee form inputs (<see cref="FeeSubmission.Parse"/>).</summary>
public enum FeeSubmissionStatus
{
    /// <summary>Preset (and custom percent when needed) can be saved.</summary>
    Valid,

    /// <summary>Inputs missing, not JSON, or the preset is unknown.</summary>
    InvalidInput,

    /// <summary>Custom preset with a missing, unreadable or out-of-range percent.</summary>
    InvalidPercent,
}
