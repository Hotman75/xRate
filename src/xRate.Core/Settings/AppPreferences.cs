using System.Text.Json.Serialization;
using xRate.Core.History;

namespace xRate.Core.Settings;

/// <summary>
/// v2 preferences, stored in preferences.json (settings.json keeps its v1 format, which the old extension rewrites).
/// </summary>
public sealed class AppPreferences
{
    /// <summary>Current schema version of preferences.json.</summary>
    public const int CurrentSchemaVersion = 2;

    /// <summary>Maximum number of favorites.</summary>
    public const int MaxFavorites = 12;

    public int SchemaVersion { get; set; } = CurrentSchemaVersion;

    /// <summary>Source currency code (big card).</summary>
    public string SourceCurrency { get; set; } = "EUR";

    /// <summary>Favorite currency codes, in display order (at most <see cref="MaxFavorites"/>).</summary>
    public List<string> Favorites { get; set; } = [];

    /// <summary>Favorite shown in the history chart; null = first favorite.</summary>
    public string? SelectedFavorite { get; set; }

    /// <summary>Last amount typed in the source card (raw text); null = none.</summary>
    public string? LastAmountText { get; set; }

    public bool ShowSparklines { get; set; } = true;

    /// <summary>
    /// Period of the favorites' sparkline and change percentage (1 week by default); an unknown name reads as
    /// <see cref="TrendPeriod.Week"/>. App only: the Command Palette extension keeps one week.
    /// </summary>
    [JsonConverter(typeof(TrendPeriodJsonConverter))]
    public TrendPeriod TrendPeriod { get; set; } = TrendPeriod.Week;

    public bool ShowHistoryChart { get; set; } = true;

    /// <summary>
    /// History chart card expanded (true) or collapsed. Collapsed by default for a new installation
    /// (collapsed by default); an existing preferences.json keeps its stored value (always written).
    /// </summary>
    public bool IsChartExpanded { get; set; }

    /// <summary>Range of the history chart; an unknown name reads as <see cref="HistoryRange.Month"/>.</summary>
    [JsonConverter(typeof(HistoryRangeJsonConverter))]
    public HistoryRange ChartRange { get; set; } = HistoryRange.Month;

    /// <summary>Theme; an unknown name reads as <see cref="AppTheme.System"/>.</summary>
    [JsonConverter(typeof(AppThemeJsonConverter))]
    public AppTheme Theme { get; set; } = AppTheme.System;

    /// <summary>Use the Windows accent color instead of the brand blue.</summary>
    public bool UseWindowsAccent { get; set; }

    /// <summary>Last placement of the main window; null = default size (440x744).</summary>
    public WindowPlacement? MainPlacement { get; set; }

    /// <summary>UI language tag ("fr", "ja"...); null = Windows language.</summary>
    public string? LanguageOverride { get; set; }

    public CompactPreferences Compact { get; set; } = new();

    /// <summary>Keep running in the notification area when the window is closed.</summary>
    public bool StayInTray { get; set; }

    public OnboardingState Onboarding { get; set; } = new();

    public RatingState Rating { get; set; } = new();

    // ---------- Fees, custom rates, clipboard shortcut, history (schema 2 unchanged: missing fields keep these defaults) ----------

    /// <summary>Maximum number of custom rates.</summary>
    public const int MaxCustomRates = 24;

    /// <summary>Fee applied to the displayed amounts (off by default).</summary>
    public FeePreferences Fees { get; set; } = new();

    /// <summary>Custom rates per pair (at most <see cref="MaxCustomRates"/>).</summary>
    public List<CustomRatePreference> CustomRates { get; set; } = [];

    /// <summary>"Convert clipboard shortcut" (off by default, Ctrl+Alt+C).</summary>
    public ClipboardHotkeyPreferences ClipboardHotkey { get; set; } = new();

    /// <summary>"Quick convert shortcut" (off by default, Ctrl+Alt+K).</summary>
    public QuickConvertHotkeyPreferences QuickConvertHotkey { get; set; } = new();

    /// <summary>"Keep conversion history".</summary>
    public bool KeepConversionHistory { get; set; } = true;

    // ---------- Chart range, theme, compare (schema 2 unchanged: missing fields keep these defaults) ----------

    /// <summary>History chart in Compare mode (series normalized in %).</summary>
    public bool IsChartCompare { get; set; }

    /// <summary>
    /// Favorites left on in the Compare chart: null = no explicit choice (the first
    /// <see cref="ComparisonSelection.MaxSeries"/> currencies shown); a list = the favorites left on (codes of
    /// <see cref="Favorites"/>, no duplicates, at most <see cref="ComparisonSelection.MaxSeries"/>; sanitized on load).
    /// The curves shown are resolved by <see cref="ComparisonSelection.Resolve"/>. Replaces the earlier
    /// <c>ComparedFavorites</c> key (never published), now ignored on read.
    /// </summary>
    public List<string>? CompareSelection { get; set; }

    // ---------- Copies (schema 2 unchanged: a missing field keeps this default) ----------

    /// <summary>
    /// Decimal separator of the formatted copies (app and extension); an unknown name reads as
    /// <see cref="CopyDecimalSeparator.Automatic"/>. Display, editing and raw copies are not affected.
    /// </summary>
    [JsonConverter(typeof(CopyDecimalSeparatorJsonConverter))]
    public CopyDecimalSeparator CopyDecimalSeparator { get; set; } = CopyDecimalSeparator.Automatic;
}
