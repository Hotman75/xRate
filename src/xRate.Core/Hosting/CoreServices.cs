using xRate.Core.Alerts;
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
    {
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
}
