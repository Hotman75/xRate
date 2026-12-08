using xRate.Core.Alerts;
using xRate.Core.Backup;
using xRate.Core.Conversions;
using xRate.Core.Currencies;
using xRate.Core.History;
using xRate.Core.Rates;
using xRate.Core.Services;
using xRate.Core.Settings;
using xRate.Core.Widgets;

namespace xRate.Core.Hosting;

/// <summary>
/// Manual composition of the Core services (no container, no reflection: AOT / trimming friendly).
/// Order matters: catalog, then <see cref="CurrencyService.KnownCodesProvider"/>, and only then the first read
/// of <see cref="IPreferencesService.Current"/> (migration and sanitizing validate codes through the catalog).
/// Sets the static <see cref="CurrencyService.KnownCodesProvider"/>: call once per process.
/// </summary>
public static class CoreServicesFactory
{
    /// <summary>
    /// Builds the services on the <see cref="Helpers.PathHelper"/> files
    /// (call <see cref="Helpers.PathHelper.Initialize"/> first).
    /// </summary>
    public static CoreServices Create(CoreServicesOptions options)
    {
        ArgumentNullException.ThrowIfNull(options);
        return Create(options, CoreServicesPaths.FromPathHelper(options.DemoMode));
    }

    /// <summary>
    /// Explicit paths and injectable dependencies (unit tests).
    /// <paramref name="rateProvider"/> null: <see cref="DemoRateProvider"/> in demo mode, otherwise Frankfurter
    /// with the fawazahmed0 fallback. <paramref name="catalogHttpClient"/> null: shared Frankfurter client.
    /// <paramref name="isInternetAvailable"/> null: Windows network status (always online in demo mode).
    /// </summary>
    internal static CoreServices Create(
        CoreServicesOptions options,
        CoreServicesPaths paths,
        IRateProvider? rateProvider = null,
        HttpClient? catalogHttpClient = null,
        Func<bool>? isInternetAvailable = null)
    {
        ArgumentNullException.ThrowIfNull(options);
        ArgumentNullException.ThrowIfNull(paths);

        bool demo = options.DemoMode;
        // Demo options (null = fixed seed); never read outside the demo mode.
        DemoProfile? profile = demo ? options.DemoProfile : null;
        bool samples = profile is { IncludeSamples: true };
        TimeProvider time = options.TimeProvider ?? (demo ? DemoRateProvider.Clock : TimeProvider.System);
        Func<bool>? online = demo ? (isInternetAvailable ?? AlwaysOnline) : isInternetAvailable;

        // 1. Catalog, then the code validation it backs.
        // Demo: frozen built-in list (deterministic, no network, currencies.json untouched).
        var catalog = demo ? CurrencyCatalog.CreateFrozen() : new CurrencyCatalog(paths.Currencies, catalogHttpClient, time);
        CurrencyService.KnownCodesProvider = code => catalog.TryGet(code, out _);

        // 2. One rate source shared by rates, history and alerts.
        IRateProvider provider = rateProvider ?? (demo ? new DemoRateProvider() : CreateDefaultProvider(online, time));
        var rates = new CurrencyService(paths.RatesCache, provider, online, time);
        var history = new HistoryService(provider, new HistoryStore(paths.HistoryDirectory), time);
        //    Demo --samples: sample alerts in memory (no alerts.json read or written).
        //    The extension (BackUpCorruptPreferences false) never moves alerts.json to alerts.json.bak.
        IAlertStore alerts = samples
            ? new DemoAlertStore(DemoSampleData.CreateAlerts(profile!))
            : new AlertStore(paths.Alerts, backUpCorruptFile: options.BackUpCorruptPreferences);
        var alertChecker = new AlertChecker(alerts, (b, q, ct) => FetchRatesAsync(provider, b, q, ct), time);

        // 3. Preferences last: first read (migration from settings.json v1) with the catalog wired.
        //    Demo: deterministic seed kept in memory (no preferences.json read or written).
        IPreferencesService preferences = demo
            ? new InMemoryPreferencesService(DemoPreferencesSeed.Create(onboardingCompleted: !options.DemoShowsWelcome, profile))
            : new PreferencesService(paths.Preferences, paths.LegacySettings, time,
                backUpCorruptFile: options.BackUpCorruptPreferences);
        _ = preferences.Current;
        // Writes by the other process (app <-> Command Palette extension) are reloaded at once and raise
        // Changed. Never creates the file nor its folder (no watching when the folder is missing).
        if (preferences is PreferencesService watched) watched.StartWatching();

        // 4. UI alert edits, cache-only alert check, widget cards.
        var alertManager = new AlertManager(alerts);
        var cacheAlertChecker = new AlertChecker(alerts, CachedAlertRates.From(rates), time);
        //    Card texts from the options (English when not given).
        //    Currency names in the language of the texts, read time only.
        ICurrencyCatalog widgetCatalog = options.WidgetTexts?.CurrencyNamesLanguage is { Length: > 0 } namesLanguage
            ? new LocalizedCurrencyCatalog(catalog, namesLanguage)
            : catalog;
        var widgetComposer = new WidgetCardComposer(preferences, rates, history, widgetCatalog, time, options.WidgetTexts);

        // 5. Targeted favorites edit of preferences.json (creates a missing file only with CreatePreferencesOnFirstEdit,
        //    from the initial preferences served above). Demo: nothing is written. The initial preferences come from
        //    PreferencesService itself: a wrapped service would disable the creation, which
        //    CoreServices.CreatesPreferencesOnFirstEdit exposes to the tests (CoreServicesFactoryExtensionOptionsTests).
        Func<AppPreferences>? initialPreferences = options.CreatePreferencesOnFirstEdit && preferences is PreferencesService seedSource
            ? seedSource.BuildInitialPreferences
            : null;
        ISharedFavoritesEditor sharedFavorites = demo
            ? UnavailableSharedFavoritesEditor.Instance
            : new SharedFavoritesEditor(paths.Preferences, initialPreferences);

        // 6. Dated rates and free ranges on the shared rate source (in memory only; the demo provider serves
        //    its frozen series), stateless backup. Conversion history in conversions.json next to preferences.json;
        //    demo: in memory, nothing written.
        IHistoricalRates historicalRates = new HistoricalRateService(provider, time);
        IHistoryRangeService historyRange = new HistoryRangeService(provider, time);
        IConversionHistory conversionHistory = demo
            ? (samples ? DemoSampleData.CreateConversionHistory(profile!) : new InMemoryConversionHistory())
            : new ConversionHistoryStore(ConversionsPath(paths), () => preferences.Current.KeepConversionHistory);
        ISettingsBackup backup = new SettingsBackup();

        // 7. Targeted fee edit of preferences.json (same creation rule as the favorites) and conversion history and
        //    alerts re-read on each call (never written). Demo: nothing read from nor written to the user's files.
        ISharedFeeEditor sharedFees = demo
            ? UnavailableSharedFeeEditor.Instance
            : new SharedFeeEditor(paths.Preferences, initialPreferences);
        ISharedCopyFormatEditor sharedCopyFormat = demo
            ? UnavailableSharedCopyFormatEditor.Instance
            : new SharedCopyFormatEditor(paths.Preferences, initialPreferences);
        IConversionHistoryReader conversionHistoryReader = demo
            ? new SnapshotConversionHistoryReader(conversionHistory)
            : new ConversionHistoryReader(ConversionsPath(paths));
        IAlertListReader alertsReader = samples ? new SnapshotAlertListReader(alerts) : new AlertListReader(paths.Alerts);

        return new CoreServices(
            rates, catalog, preferences, history, alerts, alertChecker,
            alertManager, cacheAlertChecker, widgetComposer, sharedFavorites, time, demo,
            historicalRates, historyRange, conversionHistory, backup)
        {
            SharedFees = sharedFees,
            SharedCopyFormat = sharedCopyFormat,
            ConversionHistoryReader = conversionHistoryReader,
            AlertsReader = alertsReader,
            CreatesPreferencesOnFirstEdit = !demo && initialPreferences is not null,
        };
    }

    private static bool AlwaysOnline() => true;

    /// <summary>conversions.json, in the folder of preferences.json (app data folder).</summary>
    internal static string ConversionsPath(CoreServicesPaths paths) =>
        Path.Combine(Path.GetDirectoryName(Path.GetFullPath(paths.Preferences)) ?? ".", "conversions.json");

    private static FailoverRateProvider CreateDefaultProvider(Func<bool>? isInternetAvailable, TimeProvider time) =>
        new(new FrankfurterProvider(null, time), new FawazProvider(null, time), isInternetAvailable, time);

    /// <summary>Rates of 1 <paramref name="base"/> for the alert check; null when unavailable or codes invalid.</summary>
    internal static async Task<IReadOnlyDictionary<string, double>?> FetchRatesAsync(
        IRateProvider provider, string @base, IReadOnlyCollection<string> quotes, CancellationToken ct)
    {
        if (!CurrencyCode.TryParse(@base, out var baseCode)) return null;

        var quoteCodes = new List<CurrencyCode>(quotes.Count);
        foreach (var quote in quotes)
        {
            if (CurrencyCode.TryParse(quote, out var code)) quoteCodes.Add(code);
        }
        if (quoteCodes.Count == 0) return null;

        var snapshot = await provider.GetLatestAsync(baseCode, quoteCodes, ct).ConfigureAwait(false);
        return snapshot?.Rates;
    }
}
