using xRate.Core.Alerts;
using xRate.Core.Settings;

namespace xRate.Core.Backup;

/// <summary>
/// Content of an imported xrate-backup.json (phase 7b §2.9): favorites, source, appearance, fees, custom rates
/// and alerts. Never window placement, shortcuts nor settings.json.
/// </summary>
/// <param name="Preferences">
/// Backed-up preferences, on top of the defaults (fields outside the backup keep their default value: the importer
/// copies only the backed-up fields into the current preferences, then sanitizes them).
/// </param>
/// <param name="Alerts">Rate alerts of the backup.</param>
public sealed record BackupDocument(AppPreferences Preferences, IReadOnlyList<RateAlert> Alerts);
