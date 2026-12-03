using xRate.Core.Alerts;
using xRate.Core.Settings;

namespace xRate.Core.Backup;

/// <summary>
/// Neutral <see cref="ISettingsBackup"/>: exports nothing (empty text) and imports nothing (null).
/// Lot 0 placeholder, replaced by <c>SettingsBackup</c> (Lot A, T8).
/// </summary>
internal sealed class UnavailableSettingsBackup : ISettingsBackup
{
    public static UnavailableSettingsBackup Instance { get; } = new();

    private UnavailableSettingsBackup()
    {
    }

    public string Export(AppPreferences p, IReadOnlyList<RateAlert> alerts) => string.Empty;

    public BackupDocument? Import(string json) => null;
}
