using xRate.Core.Settings;

namespace xRate.Core.Backup;

/// <summary>
/// Preferences saved in xrate-backup.json: favorites, source, appearance, fees and custom rates. Never the window
/// placement, the shortcuts (compact mode, clipboard), the language nor anything of settings.json.
/// A missing field (null) keeps its default value on import.
/// </summary>
internal sealed class BackupPreferences
{
    public string? SourceCurrency { get; set; }

    public List<string>? Favorites { get; set; }

    public string? SelectedFavorite { get; set; }

    public AppTheme? Theme { get; set; }

    public bool? UseWindowsAccent { get; set; }

    public bool? ShowSparklines { get; set; }

    public bool? ShowHistoryChart { get; set; }

    public FeePreferences? Fees { get; set; }

    public List<CustomRatePreference>? CustomRates { get; set; }
}
