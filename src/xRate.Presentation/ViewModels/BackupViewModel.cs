using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using xRate.Core.Alerts;
using xRate.Core.Backup;
using xRate.Core.Settings;
using xRate.Presentation.Abstractions;

namespace xRate.Presentation.ViewModels;

/// <summary>
/// "Backup" section of the settings: "Export settings..." / "Import settings..."
/// (xrate-backup.json: favorites, source, appearance, fees, custom rates, alerts; never placement, shortcuts nor
/// settings.json). Import: <see cref="ISettingsBackup.Import"/> (sanitized by Core) → preferences updater for the
/// backed-up fields + <see cref="IAlertManager"/> for the alerts not already present; "Settings imported",
/// "This file can't be imported." or a partial import; no failure is ever thrown to the UI. Unavailable in demo mode.
/// </summary>
public sealed partial class BackupViewModel : ObservableObject
{
    /// <summary>Suggested file name.</summary>
    public const string FileName = "xrate-backup.json";

    /// <summary>Extension of the backup file.</summary>
    public const string Extension = ".json";

    private readonly IPreferencesService _preferences;
    private readonly Func<Action<AppPreferences>, Task> _updatePreferences;
    private readonly ISettingsBackup _backup;
    private readonly IFileDialogs _files;
    private readonly IAlertManager _alerts;
    private readonly IAppTexts _texts;

    /// <param name="preferences">Current preferences (export).</param>
    /// <param name="updatePreferences">Single write point (PreferencesUpdater.UpdateAsync).</param>
    /// <param name="backup">Backup format.</param>
    /// <param name="files">Save / open dialogs.</param>
    /// <param name="alerts">Alert edits (export and import of the alerts).</param>
    /// <param name="isDemo">Demo mode: export and import unavailable.</param>
    /// <param name="texts">App texts.</param>
    public BackupViewModel(
        IPreferencesService preferences,
        Func<Action<AppPreferences>, Task> updatePreferences,
        ISettingsBackup backup,
        IFileDialogs files,
        IAlertManager alerts,
        bool isDemo,
        IAppTexts texts)
    {
        ArgumentNullException.ThrowIfNull(preferences);
        ArgumentNullException.ThrowIfNull(updatePreferences);
        ArgumentNullException.ThrowIfNull(backup);
        ArgumentNullException.ThrowIfNull(files);
        ArgumentNullException.ThrowIfNull(alerts);
        ArgumentNullException.ThrowIfNull(texts);
        _preferences = preferences;
        _updatePreferences = updatePreferences;
        _backup = backup;
        _files = files;
        _alerts = alerts;
        _texts = texts;
        IsAvailable = !isDemo;
    }

    /// <summary>Export and import offered (not in demo mode).</summary>
    public bool IsAvailable { get; }

    /// <summary>Export or import in progress.</summary>
    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(CanRun))]
    [NotifyCanExecuteChangedFor(nameof(ExportCommand), nameof(ImportCommand))]
    public partial bool IsBusy { get; private set; }

    /// <summary>Result of the last operation ("Saved", "Settings imported", "This file can't be imported."); empty otherwise.</summary>
    [ObservableProperty]
    public partial string StatusText { get; private set; } = string.Empty;

    /// <summary>The last operation failed (error style of <see cref="StatusText"/>).</summary>
    [ObservableProperty]
    public partial bool HasError { get; private set; }

    /// <summary>Buttons enabled.</summary>
    public bool CanRun => IsAvailable && !IsBusy;

    /// <summary>"Backup".</summary>
    public string HeaderText => _texts.BackupHeader;

    /// <summary>"Export settings...".</summary>
    public string ExportText => _texts.ExportSettings;

    /// <summary>"Import settings...".</summary>
    public string ImportText => _texts.ImportSettings;

    /// <summary>Saves xrate-backup.json; false when cancelled or failed (any failure is shown, never thrown).</summary>
    [RelayCommand(CanExecute = nameof(CanRun))]
    private async Task<bool> ExportAsync()
    {
        if (!CanRun) return false;
        IsBusy = true;
        try
        {
            IReadOnlyList<RateAlert> alerts = await _alerts.ListAsync(CancellationToken.None);
            string json = _backup.Export(_preferences.Current, alerts);
            bool saved = await _files.SaveTextAsync(FileName, Extension, json);
            SetStatus(saved ? _texts.Saved : string.Empty, error: false);
            return saved;
        }
        catch (Exception ex)
        {
            System.Diagnostics.Debug.WriteLine($"BackupViewModel: export failed: {ex.Message}");
            SetStatus(_texts.BackupExportFailed, error: true);
            return false;
        }
        finally
        {
            IsBusy = false;
        }
    }

    /// <summary>
    /// Asks for a backup and imports it; false when cancelled, invalid or not written. The document is validated in
    /// full before any write; preferences written but alerts not all added: "partial import" (any failure is shown,
    /// never thrown).
    /// </summary>
    [RelayCommand(CanExecute = nameof(CanRun))]
    private async Task<bool> ImportAsync()
    {
        if (!CanRun) return false;
        IsBusy = true;
        bool preferencesWritten = false;
        try
        {
            string? json = await _files.OpenTextAsync(Extension);
            if (json is null)
            {
                SetStatus(string.Empty, error: false); // cancelled
                return false;
            }

            if (Validate(_backup.Import(json)) is not { } document)
            {
                SetStatus(_texts.BackupImportFailed, error: true);
                return false;
            }

            await _updatePreferences(p => ApplyTo(p, document.Preferences));
            preferencesWritten = true;

            if (!await ImportAlertsAsync(document.Alerts))
            {
                SetStatus(_texts.BackupImportPartial, error: true);
                return false;
            }

            SetStatus(_texts.SettingsImported, error: false);
            return true;
        }
        catch (Exception ex)
        {
            System.Diagnostics.Debug.WriteLine($"BackupViewModel: import failed: {ex.Message}");
            SetStatus(preferencesWritten ? _texts.BackupImportPartial : _texts.BackupImportFailed, error: true);
            return false;
        }
        finally
        {
            IsBusy = false;
        }
    }

    /// <summary>
    /// Checks the whole document before writing anything: preferences present and copyable, alerts present.
    /// Null when the document can't be imported.
    /// </summary>
    internal static BackupDocument? Validate(BackupDocument? document)
    {
        if (document?.Preferences is null || document.Alerts is null) return null;
        try
        {
            ApplyTo(new AppPreferences(), document.Preferences);
        }
        catch (Exception ex)
        {
            System.Diagnostics.Debug.WriteLine($"BackupViewModel: invalid backup preferences: {ex.Message}");
            return null;
        }
        return document;
    }

    /// <summary>Copies the backed-up fields of <paramref name="imported"/> into <paramref name="p"/> (nothing else changes).</summary>
    internal static void ApplyTo(AppPreferences p, AppPreferences imported)
    {
        p.SourceCurrency = imported.SourceCurrency;
        p.Favorites = [.. imported.Favorites ?? []];
        p.SelectedFavorite = imported.SelectedFavorite;
        p.Theme = imported.Theme;
        p.UseWindowsAccent = imported.UseWindowsAccent;
        p.ShowSparklines = imported.ShowSparklines;
        p.ShowHistoryChart = imported.ShowHistoryChart;
        var fees = imported.Fees ?? new FeePreferences();
        p.Fees = new FeePreferences { Enabled = fees.Enabled, Percent = fees.Percent, Preset = fees.Preset };
        p.CustomRates = [.. (imported.CustomRates ?? []).Where(r => r is not null)
            .Select(r => new CustomRatePreference { Base = r.Base, Quote = r.Quote, Rate = r.Rate })];
        p.CopyDecimalSeparator = imported.CopyDecimalSeparator;
    }

    /// <summary>
    /// Adds the alerts of the backup that are not already there (same pair, direction and threshold).
    /// False when at least one could not be added (limit reached, refused): partial import.
    /// </summary>
    private async Task<bool> ImportAlertsAsync(IReadOnlyList<RateAlert> imported)
    {
        if (imported.Count == 0) return true;
        bool complete = true;
        IReadOnlyList<RateAlert> existing = await _alerts.ListAsync(CancellationToken.None);
        foreach (var alert in imported)
        {
            if (existing.Any(e => IsSame(e, alert))) continue;
            var result = await _alerts.AddAsync(
                new AlertDraft(alert.Base, alert.Quote, alert.Direction, alert.Threshold, alert.Rearm), null, CancellationToken.None);
            if (result.Error == AlertValidationError.TooManyAlerts) return false;
            if (result.Alert is not { } added)
            {
                complete = false;
                continue;
            }
            if (!alert.IsEnabled && !await _alerts.SetEnabledAsync(added.Id, false, null, CancellationToken.None)) complete = false;
        }
        return complete;
    }

    private static bool IsSame(RateAlert a, RateAlert b) =>
        string.Equals(a.Base, b.Base, StringComparison.OrdinalIgnoreCase)
        && string.Equals(a.Quote, b.Quote, StringComparison.OrdinalIgnoreCase)
        && a.Direction == b.Direction
        && a.Threshold == b.Threshold;

    private void SetStatus(string text, bool error)
    {
        StatusText = text;
        HasError = error;
    }
}
