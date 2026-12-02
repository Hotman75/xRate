namespace xRate.Core.Conversions;

/// <summary>Root object of conversions.json (versioned so the format can evolve).</summary>
internal sealed class ConversionHistoryFile
{
    public const int CurrentVersion = 1;

    public int Version { get; set; } = CurrentVersion;

    /// <summary>Entries, newest first.</summary>
    public List<ConversionRecord>? Items { get; set; } = [];
}
