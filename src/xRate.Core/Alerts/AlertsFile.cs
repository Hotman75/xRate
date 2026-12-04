namespace xRate.Core.Alerts;

/// <summary>Root object of alerts.json (versioned so the format can evolve).</summary>
internal sealed class AlertsFile
{
    public const int CurrentVersion = 1;

    public int Version { get; set; } = CurrentVersion;

    public List<RateAlert>? Alerts { get; set; } = [];
}
