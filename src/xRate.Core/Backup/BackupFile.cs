using xRate.Core.Alerts;

namespace xRate.Core.Backup;

/// <summary>Root object of xrate-backup.json (phase 7b §2.9).</summary>
internal sealed class BackupFile
{
    /// <summary>Marker of an xRate backup (a JSON without it is refused).</summary>
    public const string FormatName = "xRate.backup";

    public const int CurrentVersion = 1;

    /// <summary>Null by default so that a JSON without the marker is refused; set by the exporter.</summary>
    public string? Format { get; set; }

    public int Version { get; set; } = CurrentVersion;

    public BackupPreferences? Preferences { get; set; }

    public List<RateAlert>? Alerts { get; set; }
}
