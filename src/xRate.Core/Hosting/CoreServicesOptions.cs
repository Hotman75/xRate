namespace xRate.Core.Hosting;

/// <summary>Options of <see cref="CoreServicesFactory.Create(CoreServicesOptions)"/>.</summary>
public sealed record CoreServicesOptions
{
    /// <summary>
    /// Demo mode (reproducible Store screenshots): frozen rates and clock (<see cref="Rates.DemoRateProvider"/>),
    /// no network for rates, history or the catalog (frozen built-in list), the shared rates cache is never written.
    /// Preferences are seeded by <see cref="DemoPreferencesSeed"/> and kept in memory only; history and alerts go
    /// to a separate "demo" folder, so the user's real files are never modified.
    /// </summary>
    public bool DemoMode { get; init; }

    /// <summary>
    /// Demo mode only: the seeded preferences (<see cref="DemoPreferencesSeed"/>) leave the welcome dialog pending
    /// (welcome screenshot). Ignored outside the demo mode.
    /// </summary>
    public bool DemoShowsWelcome { get; init; }

    /// <summary>
    /// Phase 9, demo mode only: profile of the demo options (<c>--source</c>, <c>--amount</c>, <c>--favorites</c>,
    /// <c>--selected</c>, <c>--range</c>, <c>--samples</c>) applied to the seeded preferences; with
    /// <see cref="DemoProfile.IncludeSamples"/>, sample alerts and conversions in memory (<see cref="DemoSampleData"/>).
    /// Null = the fixed seed, behavior unchanged. Ignored outside the demo mode.
    /// </summary>
    public DemoProfile? DemoProfile { get; init; }

    /// <summary>
    /// Clock shared by the services; null = <see cref="TimeProvider.System"/>
    /// (<see cref="Rates.DemoRateProvider.Clock"/> in demo mode).
    /// </summary>
    public TimeProvider? TimeProvider { get; init; }

    /// <summary>
    /// Phase 8: localized texts of the widget card (<see cref="Widgets.WidgetCardComposer"/>);
    /// null = <see cref="Widgets.WidgetTexts.English"/>.
    /// </summary>
    public Widgets.WidgetTexts? WidgetTexts { get; init; }
}
