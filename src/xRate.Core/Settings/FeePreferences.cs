using System.Text.Json.Serialization;

namespace xRate.Core.Settings;

/// <summary>Fee applied to the displayed amounts (phase 7b §2.1). Off by default.</summary>
public sealed class FeePreferences
{
    /// <summary>Lowest fee, in percent.</summary>
    public const double MinPercent = -25;

    /// <summary>Highest fee, in percent.</summary>
    public const double MaxPercent = 25;

    public bool Enabled { get; set; }

    /// <summary>Fee in percent (<see cref="MinPercent"/> to <see cref="MaxPercent"/>); positive = less target currency.</summary>
    public double Percent { get; set; }

    /// <summary>Preset; an unknown value in the file reads as <see cref="FeePreset.Custom"/> (<see cref="FeePresetJsonConverter"/>).</summary>
    [JsonConverter(typeof(FeePresetJsonConverter))]
    public FeePreset Preset { get; set; } = FeePreset.None;
}
