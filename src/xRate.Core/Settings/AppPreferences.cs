using xRate.Core.History;

namespace xRate.Core.Settings;

/// <summary>
/// v2 preferences, stored in preferences.json (settings.json keeps its v1 format, see CLAUDE.md).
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

    public bool ShowHistoryChart { get; set; } = true;

    /// <summary>History chart card expanded (true) or collapsed.</summary>
    public bool IsChartExpanded { get; set; } = true;

    public HistoryRange ChartRange { get; set; } = HistoryRange.Month;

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
}
