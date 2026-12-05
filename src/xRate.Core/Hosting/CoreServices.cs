using xRate.Core.Alerts;
using xRate.Core.Backup;
using xRate.Core.Conversions;
using xRate.Core.Currencies;
using xRate.Core.History;
using xRate.Core.Services;
using xRate.Core.Settings;
using xRate.Core.Widgets;

namespace xRate.Core.Hosting;

/// <summary>
/// Core services of one process, built once by <see cref="CoreServicesFactory"/> (a single instance of each:
/// one <see cref="CurrencyService"/>, one catalog...). Lifetime = process.
/// </summary>
public sealed class CoreServices
{
    internal CoreServices(
        CurrencyService rates,
        CurrencyCatalog catalog,
        IPreferencesService preferences,
        IHistoryService history,
        IAlertStore alerts,
        AlertChecker alertChecker,
        IAlertManager alertManager,
        IAlertChecker cacheAlertChecker,
        IWidgetCardComposer widgetComposer,
        ISharedFavoritesEditor sharedFavorites,
        TimeProvider time,
        bool isDemo)
        : this(
            rates, catalog, preferences, history, alerts, alertChecker, alertManager, cacheAlertChecker,
            widgetComposer, sharedFavorites, time, isDemo,
            UnavailableHistoricalRates.Instance, UnavailableHistoryRangeService.Instance,
            new InMemoryConversionHistory(), UnavailableSettingsBackup.Instance)
    {
    }

    /// <summary>Same services plus dated rates, free-range history, conversion history and backup.</summary>
    internal CoreServices(
        CurrencyService rates,
        CurrencyCatalog catalog,
        IPreferencesService preferences,
        IHistoryService history,
        IAlertStore alerts,
        AlertChecker alertChecker,
        IAlertManager alertManager,
        IAlertChecker cacheAlertChecker,
        IWidgetCardComposer widgetComposer,
        ISharedFavoritesEditor sharedFavorites,
        TimeProvider time,
        bool isDemo,
        IHistoricalRates historicalRates,
        IHistoryRangeService historyRange,
        IConversionHistory conversionHistory,
        ISettingsBackup backup)
    {
        ArgumentNullException.ThrowIfNull(historicalRates);
        ArgumentNullException.ThrowIfNull(historyRange);
        ArgumentNullException.ThrowIfNull(conversionHistory);
        ArgumentNullException.ThrowIfNull(backup);

        HistoricalRates = historicalRates;
        HistoryRange = historyRange;
        ConversionHistory = conversionHistory;
        Backup = backup;
        Rates = rates;
        Catalog = catalog;
        Preferences = preferences;
        History = history;
        Alerts = alerts;
        AlertChecker = alertChecker;
        AlertManager = alertManager;
        CacheAlertChecker = cacheAlertChecker;
        WidgetComposer = widgetComposer;
        SharedFavorites = sharedFavorites;
        Time = time;
        IsDemo = isDemo;
    }

    /// <summary>Latest rates and conversions (shared cache rates_all.json). Implements <see cref="IRatesService"/>.</summary>
    public CurrencyService Rates { get; }

    /// <summary>Currency catalog, already wired to <see cref="CurrencyService.KnownCodesProvider"/>.</summary>
    public CurrencyCatalog Catalog { get; }

    /// <summary>v2 preferences (preferences.json).</summary>
    public IPreferencesService Preferences { get; }

    /// <summary>Rate history (chart, sparklines).</summary>
    public IHistoryService History { get; }

    /// <summary>Alerts store (alerts.json).</summary>
    public IAlertStore Alerts { get; }

    /// <summary>One-shot alert check, on the same rate source as <see cref="Rates"/> and <see cref="History"/>.</summary>
    public AlertChecker AlertChecker { get; }

    /// <summary>Alert edits made by the UI (writes under the cross-process alerts lock), on <see cref="Alerts"/>.</summary>
    public IAlertManager AlertManager { get; }

    /// <summary>
    /// Alert check on the shared rates cache of <see cref="Rates"/> only (no network call): app after a
    /// successful sync, background task after its refresh.
    /// </summary>
    public IAlertChecker CacheAlertChecker { get; }

    /// <summary>Data JSON of the Windows widget cards (preferences, shared rates cache, 7-day sparklines).</summary>
    public IWidgetCardComposer WidgetComposer { get; }

    /// <summary>
    /// Targeted edit of the favorites in preferences.json (Command Palette extension): never creates the file,
    /// keeps unknown fields. Demo mode: always <see cref="SharedFavoriteEditResult.Unavailable"/>, nothing written.
    /// </summary>
    public ISharedFavoritesEditor SharedFavorites { get; }

    /// <summary>Clock shared by the services (frozen in demo mode).</summary>
    public TimeProvider Time { get; }

    /// <summary>True in demo mode (frozen rates, no write to the user's real files).</summary>
    public bool IsDemo { get; }

    // ---------- Dated rates, free-range history, conversion history, backup ----------

    /// <summary>Rates at a past date (in memory only; never the current rate as a fallback).</summary>
    public IHistoricalRates HistoricalRates { get; }

    /// <summary>Series over a free range ("Custom" range of the chart, statistics, CSV export).</summary>
    public IHistoryRangeService HistoryRange { get; }

    /// <summary>Conversion history (conversions.json, app only; in memory in demo mode).</summary>
    public IConversionHistory ConversionHistory { get; }

    /// <summary>Settings export / import (xrate-backup.json).</summary>
    public ISettingsBackup Backup { get; }

    // ---------- Extension read access and fee edit ----------

    /// <summary>
    /// Targeted edit of the fee in preferences.json (Command Palette extension, E9): never creates the file, keeps every
    /// other field. Demo mode: always <see cref="SharedFeeEditResult.Unavailable"/>, nothing written.
    /// </summary>
    public ISharedFeeEditor SharedFees { get; internal init; } = UnavailableSharedFeeEditor.Instance;

    /// <summary>
    /// Targeted edit of the copy format (decimal separator of copies) in preferences.json (Command Palette extension
    /// settings page): same creation rule as the fee, keeps every other field. Demo mode: always
    /// <see cref="SharedCopyFormatEditResult.Unavailable"/>, nothing written.
    /// </summary>
    public ISharedCopyFormatEditor SharedCopyFormat { get; internal init; } = UnavailableSharedCopyFormatEditor.Instance;

    /// <summary>
    /// Conversion history read again on each call (Command Palette extension, E3): conversions.json, never written;
    /// demo mode: the in-memory entries of <see cref="ConversionHistory"/>.
    /// </summary>
    public IConversionHistoryReader ConversionHistoryReader { get; internal init; } = EmptyConversionHistoryReader.Instance;

    /// <summary>
    /// Rate alerts read again on each call (Command Palette extension, E7): alerts.json, never written nor moved aside;
    /// demo <c>--samples</c>: the in-memory alerts of <see cref="Alerts"/>.
    /// </summary>
    public IAlertListReader AlertsReader { get; internal init; } = EmptyAlertListReader.Instance;

    /// <summary>
    /// True when the targeted favorites and fee editors create a missing preferences.json
    /// (<see cref="CoreServicesOptions.CreatePreferencesOnFirstEdit"/> honored: the preferences service can provide
    /// the initial preferences). Lets the tests detect a silent loss of the creation.
    /// </summary>
    internal bool CreatesPreferencesOnFirstEdit { get; init; }
}
