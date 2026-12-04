using xRate.Core.History;
using xRate.Core.Settings;

namespace xRate.Core.Hosting;

/// <summary>
/// Deterministic preferences of the demo mode (reproducible Store screenshots), consistent with the mockups
/// (docs/maquettes/src/a-main.html): 1,250 EUR converted into USD, GBP, JPY, CHF and gold, USD selected.
/// Never derived from settings.json, the Windows region or a previous demo session.
/// </summary>
public static class DemoPreferencesSeed
{
    /// <summary>Source currency of the demo.</summary>
    public const string SourceCurrency = "EUR";

    /// <summary>Amount typed in the source card (raw text, culture-neutral).</summary>
    public const string AmountText = "1250";

    /// <summary>Favorites of the demo, in display order (all priced by <see cref="Rates.DemoRateProvider"/>).</summary>
    public static IReadOnlyList<string> Favorites { get; } = ["USD", "GBP", "JPY", "CHF", "XAU"];

    /// <summary>Favorite selected for the history chart.</summary>
    public const string SelectedFavorite = "USD";

    /// <summary>
    /// New preferences for a demo session (a new instance on each call).
    /// <paramref name="onboardingCompleted"/> false: the welcome dialog is shown (welcome screenshot).
    /// The rating prompt is never requested (no conversion counted).
    /// </summary>
    public static AppPreferences Create(bool onboardingCompleted = true) => Create(onboardingCompleted, profile: null);

    /// <summary>
    /// Phase 9: same seed with the values of a demo <paramref name="profile"/> (source, amount, favorites, selected
    /// favorite, chart range, Compare selection), already validated by <see cref="DemoProfile.Create"/>. Null = the fixed seed above,
    /// strictly identical to <see cref="Create(bool)"/>.
    /// </summary>
    public static AppPreferences Create(bool onboardingCompleted, DemoProfile? profile) => new()
    {
        SchemaVersion = AppPreferences.CurrentSchemaVersion,
        SourceCurrency = profile?.SourceCurrency ?? SourceCurrency,
        Favorites = profile is null ? [.. Favorites] : [.. profile.Favorites],
        SelectedFavorite = profile?.SelectedFavorite ?? SelectedFavorite,
        LastAmountText = profile?.AmountText ?? AmountText,
        ShowSparklines = true,
        ShowHistoryChart = true,
        IsChartExpanded = true,
        ChartRange = profile?.ChartRange ?? HistoryRange.Month,
        IsChartCompare = profile?.IsChartCompare ?? false,
        CompareSelection = CompareSelectionOf(profile),
        Theme = AppTheme.System,
        UseWindowsAccent = false,
        MainPlacement = null,
        LanguageOverride = null,
        Compact = new CompactPreferences(),
        StayInTray = false,
        Onboarding = new OnboardingState { Completed = onboardingCompleted },
        Rating = new RatingState(),
    };

    /// <summary>
    /// <c>--compare=A,B</c>: the selected favorite and the compared ones (<c>[selected, A, B]</c>, docs/v2/RETOURS-TESTS.md
    /// §1.2); null (no explicit choice) without profile or comparison.
    /// </summary>
    private static List<string>? CompareSelectionOf(DemoProfile? profile) =>
        profile is { IsChartCompare: true } ? [profile.SelectedFavorite, .. profile.ComparedFavorites] : null;
}
