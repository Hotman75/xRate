using xRate.Core.Currencies;
using xRate.Core.History;
using xRate.Core.Settings;
using xRate.Presentation.Abstractions;

namespace xRate.Presentation.ViewModels;

/// <summary>
/// Services of the full main screen (chart, currency picker, settings, default pair),
/// on top of those of the base <see cref="MainViewModel"/> constructor.
/// </summary>
/// <param name="History">History series (chart).</param>
/// <param name="Preferences">Preferences read and change notification (chart, settings, sparklines).</param>
/// <param name="UpdatePreferences">Single preferences write point (PreferencesUpdater.UpdateAsync app-side).</param>
/// <param name="Catalog">Currency catalog (picker, source card name and symbol).</param>
/// <param name="DefaultPairs">Default pair of settings.json v1 (Set / Reset).</param>
public sealed record MainViewModelServices(
    IHistoryService History,
    IPreferencesService Preferences,
    Func<Action<AppPreferences>, Task> UpdatePreferences,
    ICurrencyCatalog Catalog,
    IDefaultPairStore DefaultPairs)
{
    /// <summary>
    /// Phase 7b: free-range series of the chart ("Custom" range, statistics, CSV export). Null (with
    /// <see cref="FileDialogs"/> null): chart of phase 3, without these features.
    /// </summary>
    public IHistoryRangeService? HistoryRange { get; init; }

    /// <summary>Phase 7b: save dialog of the CSV export; used only with <see cref="HistoryRange"/>.</summary>
    public IFileDialogs? FileDialogs { get; init; }

    /// <summary>Phase 7b: demo mode (CSV export unavailable).</summary>
    public bool IsDemo { get; init; }
}
