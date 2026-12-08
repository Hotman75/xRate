using System.Text.Json;
using xRate.Core.Alerts;
using xRate.Core.Settings;

namespace xRate.Core.Backup;

/// <summary>
/// Export / import of xrate-backup.json: favorites, source, appearance (theme, accent, sparklines,
/// chart shown), fees, custom rates, decimal separator of copies and alerts. Never the window placement, the shortcuts nor settings.json.
/// Source-generated JSON (<see cref="BackupJsonContext"/>), no reflection. Stateless: works the same in demo mode.
/// </summary>
public sealed class SettingsBackup : ISettingsBackup
{
    public string Export(AppPreferences p, IReadOnlyList<RateAlert> alerts)
    {
        ArgumentNullException.ThrowIfNull(p);
        ArgumentNullException.ThrowIfNull(alerts);

        var file = new BackupFile
        {
            Format = BackupFile.FormatName,
            Preferences = new BackupPreferences
            {
                SourceCurrency = p.SourceCurrency,
                Favorites = p.Favorites is null ? [] : [.. p.Favorites],
                SelectedFavorite = p.SelectedFavorite,
                Theme = p.Theme,
                UseWindowsAccent = p.UseWindowsAccent,
                ShowSparklines = p.ShowSparklines,
                ShowHistoryChart = p.ShowHistoryChart,
                Fees = p.Fees is { } fees
                    ? new FeePreferences { Enabled = fees.Enabled, Percent = fees.Percent, Preset = fees.Preset }
                    : new FeePreferences(),
                CustomRates = p.CustomRates is null
                    ? []
                    : [.. p.CustomRates.Where(r => r is not null).Select(r => new CustomRatePreference { Base = r.Base, Quote = r.Quote, Rate = r.Rate })],
                CopyDecimalSeparator = (Enum.IsDefined(p.CopyDecimalSeparator) ? p.CopyDecimalSeparator : CopyDecimalSeparator.Automatic).ToString(),
            },
            Alerts = SanitizeAlerts(alerts),
        };
        return JsonSerializer.Serialize(file, BackupJsonContext.Default.BackupFile);
    }

    public BackupDocument? Import(string json)
    {
        if (string.IsNullOrWhiteSpace(json)) return null;

        try
        {
            // A BOM left by a reader that does not strip it would make the JSON invalid.
            var file = JsonSerializer.Deserialize(json.TrimStart('﻿'), BackupJsonContext.Default.BackupFile);
            if (file is null || !string.Equals(file.Format, BackupFile.FormatName, StringComparison.Ordinal)) return null;

            var preferences = new AppPreferences();
            if (file.Preferences is { } b)
            {
                if (b.SourceCurrency is not null) preferences.SourceCurrency = b.SourceCurrency;
                if (b.Favorites is not null) preferences.Favorites = [.. b.Favorites.Where(f => f is not null)];
                if (b.SelectedFavorite is not null) preferences.SelectedFavorite = b.SelectedFavorite;
                if (b.Theme is { } theme) preferences.Theme = theme;
                if (b.UseWindowsAccent is { } accent) preferences.UseWindowsAccent = accent;
                if (b.ShowSparklines is { } sparklines) preferences.ShowSparklines = sparklines;
                if (b.ShowHistoryChart is { } chart) preferences.ShowHistoryChart = chart;
                if (b.Fees is not null) preferences.Fees = b.Fees;
                if (b.CustomRates is not null) preferences.CustomRates = b.CustomRates;
                if (b.CopyDecimalSeparator is not null) preferences.CopyDecimalSeparator = ParseSeparator(b.CopyDecimalSeparator);
            }

            return new BackupDocument(PreferencesSanitizer.Sanitize(preferences), SanitizeAlerts(file.Alerts));
        }
        catch (Exception ex) when (ex is JsonException or NotSupportedException or ArgumentException or InvalidOperationException or FormatException)
        {
            System.Diagnostics.Debug.WriteLine($"SettingsBackup: invalid backup: {ex.Message}");
            return null;
        }
    }

    /// <summary>A defined name (any case); anything else (later version, hand edit) reads as Automatic.</summary>
    private static CopyDecimalSeparator ParseSeparator(string name)
    {
        string trimmed = name.Trim();
        return trimmed.Length > 0 && char.IsLetter(trimmed[0]) && !trimmed.Contains(',')
            && Enum.TryParse(trimmed, ignoreCase: true, out CopyDecimalSeparator parsed) && Enum.IsDefined(parsed)
            ? parsed
            : CopyDecimalSeparator.Automatic;
    }

    /// <summary>Valid alerts only, normalized, without duplicate ids, at most <see cref="AlertValidator.MaxAlerts"/>.</summary>
    private static List<RateAlert> SanitizeAlerts(IReadOnlyList<RateAlert>? alerts)
    {
        var result = new List<RateAlert>();
        if (alerts is null) return result;

        var ids = new HashSet<Guid>();
        foreach (var alert in alerts)
        {
            if (result.Count == AlertValidator.MaxAlerts) break;
            if (alert is null || AlertValidator.Validate(alert) != AlertValidationError.None) continue;
            if (!ids.Add(alert.Id)) continue;
            result.Add(AlertValidator.Normalize(alert));
        }
        return result;
    }
}
