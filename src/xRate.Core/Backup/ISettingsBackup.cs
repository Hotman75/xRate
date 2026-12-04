using xRate.Core.Alerts;
using xRate.Core.Settings;

namespace xRate.Core.Backup;

/// <summary>Export / import of the settings between PCs (phase 7b §2.9, "Backup", xrate-backup.json).</summary>
public interface ISettingsBackup
{
    /// <summary>JSON of the backup of <paramref name="p"/> and <paramref name="alerts"/> (see <see cref="BackupDocument"/>).</summary>
    string Export(AppPreferences p, IReadOnlyList<RateAlert> alerts);

    /// <summary>Content of a backup; null when <paramref name="json"/> is not a valid backup ("This file can't be imported."). Never throws.</summary>
    BackupDocument? Import(string json);
}
