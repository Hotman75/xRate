using xRate.Core.Alerts;
using xRate.Core.Currencies;
using xRate.Core.History;
using xRate.Core.Services;
using xRate.Core.Settings;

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
        TimeProvider time,
        bool isDemo)
    {
        Rates = rates;
        Catalog = catalog;
        Preferences = preferences;
        History = history;
        Alerts = alerts;
        AlertChecker = alertChecker;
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

    /// <summary>Clock shared by the services (frozen in demo mode).</summary>
    public TimeProvider Time { get; }

    /// <summary>True in demo mode (frozen rates, no write to the user's real files).</summary>
    public bool IsDemo { get; }
}
