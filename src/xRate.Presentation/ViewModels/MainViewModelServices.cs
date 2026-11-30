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
    IDefaultPairStore DefaultPairs);
