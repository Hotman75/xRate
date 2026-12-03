using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Threading;
using System.Threading.Tasks;
using xRate.Core.Currencies;
using xRate.Core.Helpers;
using xRate.Core.Hosting;
using xRate.Core.Rates.Adjustments;
using xRate.Core.Services;
using xRate.Core.Settings;
using xRate.Presentation.Palette;
using xRate.Presentation.Palette.Search;
using xRateExt.Text;

namespace xRateExt.Hosting;

/// <summary>
/// Core services of the extension process, built on first use by <see cref="CoreServicesFactory.Create(CoreServicesOptions)"/>
/// (once per process: the factory sets static state). Named <c>PaletteHost</c> because the Toolkit already has an
/// <c>ExtensionHost</c> class. Thread-safe.
/// </summary>
[System.Diagnostics.CodeAnalysis.SuppressMessage("Design", "CA1001",
    Justification = "SemaphoreSlim without AvailableWaitHandle: nothing to release; the host lives as long as the process.")]
internal sealed class PaletteHost
{
    private static readonly CurrencyCode DefaultSource = CurrencyCode.Parse("EUR");
    private static readonly CurrencyCode DefaultTarget = CurrencyCode.Parse("USD");

    private readonly Lazy<CoreServices> _services = new(
        // Phase 11 (PHASE11-EXT V14): never writes preferences.json.bak, which belongs to the app.
        () => CoreServicesFactory.Create(new CoreServicesOptions { BackUpCorruptPreferences = false }),
        LazyThreadSafetyMode.ExecutionAndPublication);

    private readonly Lazy<PaletteRateAcquirer> _acquirer;
    private readonly Lazy<PreferencesRateAdjustment> _adjustment;
    private readonly Lazy<ICurrencyCatalog> _catalog;

    // settings.json v1, read and written only here (SaveDefaultPairAsync, from the Settings form). SettingsService is not thread-safe.
    private readonly SettingsService _settings = new();
    private readonly object _settingsLock = new();
    private readonly SemaphoreSlim _settingsSaveGate = new(1, 1); // one save at a time (async: never held under _settingsLock)
    private FileStamp? _settingsStamp; // stamp of the last read (null: never read); guarded by _settingsLock
    private UserSettings _cachedSettings = new();

    // FavoritesChanged: Preferences.Changed filtered to the fields the pages show.
    private readonly FavoritesChangeFilter _favoritesFilter = new();
    private readonly object _favoritesLock = new();
    private EventHandler? _favoritesChanged;
    private bool _favoritesHooked;

    public PaletteHost()
    {
        _acquirer = new Lazy<PaletteRateAcquirer>(
            () => new PaletteRateAcquirer(Rates, ct => Rates.RefreshIfStaleAsync(ct), utcNow: null, dated: Services.HistoricalRates),
            LazyThreadSafetyMode.ExecutionAndPublication);
        _adjustment = new Lazy<PreferencesRateAdjustment>(
            () => new PreferencesRateAdjustment(Preferences), LazyThreadSafetyMode.ExecutionAndPublication);
        _catalog = new Lazy<ICurrencyCatalog>(
            () => new LocalizedCurrencyCatalog(Services.Catalog, CurrencyNamesLanguage()),
            LazyThreadSafetyMode.ExecutionAndPublication);
    }

    /// <summary>Localized texts (no service needed).</summary>
    public IPaletteTexts Texts { get; } = ResourcePaletteTexts.Instance;

    /// <summary>Core services (built on first access).</summary>
    public CoreServices Services => _services.Value;

    /// <summary>Shared rates (cache rates_all.json, v1 N14).</summary>
    public CurrencyService Rates => Services.Rates;

    /// <summary>
    /// Currency catalog (currencies.json), read with names in the Windows display language when it is one of the
    /// interface languages (phase 8, T10; English otherwise). Same instance for the process: its
    /// <see cref="ICurrencyCatalog.All"/> keeps its reference until the inner list changes.
    /// </summary>
    public ICurrencyCatalog Catalog => _catalog.Value;

    /// <summary>preferences.json (watched: <see cref="IPreferencesService.Changed"/> on external writes).</summary>
    public IPreferencesService Preferences => Services.Preferences;

    /// <summary>Targeted favorites edit (never creates preferences.json).</summary>
    public ISharedFavoritesEditor SharedFavorites => Services.SharedFavorites;

    /// <summary>
    /// Rates of a query (v1 path, mixed currencies, cache only). Phase 7b: a dated query takes the rates of
    /// <see cref="CoreServices.HistoricalRates"/> (kept in memory by this process), never today's rate.
    /// </summary>
    public PaletteRateAcquirer Acquirer => _acquirer.Value;

    /// <summary>
    /// Today for the date clause of a query ("yesterday", future check): local date of the Core clock (frozen in demo
    /// mode, like the demo rates).
    /// </summary>
    public DateOnly Today => DateOnly.FromDateTime(Services.Time.GetLocalNow().DateTime);

    /// <summary>
    /// Fee and custom rates of preferences.json (phase 7b), read only; <see cref="RateAdjustment.None"/> without the
    /// file or in demo mode.
    /// </summary>
    public RateAdjustment ReadAdjustment() => _adjustment.Value.Read();

    /// <summary>
    /// Language of the resw texts actually served (docs/v2/PHASE8.md §2.5): first application language (Windows
    /// language list, package override in Debug) offered by xRate, as MRT picks the resw folder; null (English
    /// names) when none is offered. Phase 11 (V10): the language chosen in the app (<c>LanguageOverride</c>, read at
    /// startup by <see cref="Helpers.ExtensionLanguage"/>) comes first, as for the resw texts.
    /// </summary>
    private static string? CurrencyNamesLanguage()
    {
        if (Helpers.ExtensionLanguage.Tag is { } chosen) return chosen;

        try
        {
            foreach (string tag in global::Windows.Globalization.ApplicationLanguages.Languages)
            {
                if (xRate.Presentation.Localization.LanguageCatalog.Find(tag) is { } language) return language.Tag;
            }
            return null;
        }
#pragma warning disable CA1031 // Unpackaged run: fall back on the UI culture.
        catch (Exception)
#pragma warning restore CA1031
        {
            return xRate.Presentation.Localization.LanguageCatalog.Find(CultureInfo.CurrentUICulture.Name)?.Tag;
        }
    }

    /// <summary>The fee or the custom rates of preferences.json changed (app write). Raised on a thread-pool thread.</summary>
    public event EventHandler? AdjustmentChanged
    {
        add => _adjustment.Value.Changed += value;
        remove => _adjustment.Value.Changed -= value;
    }

    /// <summary>
    /// preferences.json changed on a field the palette pages show (favorites, their source, selected favorite) or
    /// became available / unavailable. Window, theme or chart writes of the app are filtered out. Raised on a
    /// thread-pool thread.
    /// </summary>
    public event EventHandler? FavoritesChanged
    {
        add
        {
            lock (_favoritesLock)
            {
                _favoritesChanged += value;
                if (_favoritesHooked) return;
                _favoritesHooked = true;
                _favoritesFilter.Prime(Preferences.ReadLatest(), IsFavoritesEditable());
                Preferences.Changed += OnPreferencesChanged;
            }
        }
        remove
        {
            lock (_favoritesLock) _favoritesChanged -= value;
        }
    }

    /// <summary>
    /// Context of one query: Windows culture, default pair from settings.json (v1 N13). The file is re-read only when
    /// its date or size changed, so a change made in Settings or by hand is still seen on the next query.
    /// </summary>
    public PaletteContext CreateContext()
    {
        UserSettings settings = ReadSettings();

        return new PaletteContext(
            CultureInfo.CurrentCulture,
            ParseOr(settings.DefaultFrom, DefaultSource),
            ParseOr(settings.DefaultTo, DefaultTarget),
            Texts);
    }

    /// <summary>
    /// settings.json v1 as of now (codes validated by <see cref="SettingsService.GetSettings(bool)"/>), re-read only when
    /// its date or size changed. Never writes.
    /// </summary>
    public UserSettings ReadSettings()
    {
        // Services first: the catalog backs the validation of 4-5 letter codes in settings.json.
        _ = Services;

        lock (_settingsLock)
        {
            var stamp = FileStamp.Of(PathHelper.GetSettingsPath());
            if (_settingsStamp is not { } last || last != stamp)
            {
                _cachedSettings = _settings.GetSettings(forceReload: true);
                _settingsStamp = stamp;
            }

            return _cachedSettings;
        }
    }

    /// <summary>
    /// Saves the default pair to settings.json v1 (two fields, format unchanged, written by
    /// <see cref="SettingsService.SaveSettingsAsync(UserSettings)"/> through AtomicFile): true only when the file was
    /// actually replaced (the result of <c>SaveSettingsAsync</c>). Saves are serialized by an async gate; no lock is
    /// held across the write. The next <see cref="ReadSettings"/> re-reads the file whatever the outcome. Never throws.
    /// </summary>
    public async Task<bool> SaveDefaultPairAsync(CurrencyCode from, CurrencyCode to)
    {
        if (from.IsEmpty || to.IsEmpty) return false;

        bool saved = false;
        try
        {
            _ = Services;
            await _settingsSaveGate.WaitAsync().ConfigureAwait(false);
            try
            {
                Task<bool> save;
                // Synchronous part of the save (cache of SettingsService) under the read lock: ReadSettings shares it.
                lock (_settingsLock) save = _settings.SaveSettingsAsync(new UserSettings { DefaultFrom = from.Value, DefaultTo = to.Value });
                saved = await save.ConfigureAwait(false);
            }
            finally
            {
                _settingsSaveGate.Release();
            }
        }
#pragma warning disable CA1031 // Any failure is reported to the user as "Couldn't save settings".
        catch (Exception ex)
#pragma warning restore CA1031
        {
            System.Diagnostics.Debug.WriteLine($"Default pair save failed: {ex.Message}");
            saved = false;
        }

        // Re-read on the next query: the file is the truth (validated codes), saved or not.
        lock (_settingsLock) _settingsStamp = null;
        return saved;
    }

    /// <summary>
    /// Shared favorites as of now. preferences.json absent (or demo): initial preferences in memory, not editable
    /// (the composers then show "Open xRate to manage favorites"). Never creates the file.
    /// </summary>
    public PaletteFavoritesState ReadFavorites()
    {
        var services = Services;
        AppPreferences preferences = services.Preferences.ReadLatest();
        bool available = IsFavoritesEditable();

        var favorites = new List<CurrencyCode>(preferences.Favorites.Count);
        foreach (string code in preferences.Favorites)
        {
            if (CurrencyCode.TryParse(code, out var parsed) && !favorites.Contains(parsed)) favorites.Add(parsed);
        }

        return new PaletteFavoritesState(
            available, ParseOr(preferences.SourceCurrency, DefaultSource), favorites, AppPreferences.MaxFavorites);
    }

    /// <summary>Favorites can be edited: not in demo mode and preferences.json exists (never created here).</summary>
    public bool IsFavoritesEditable() => !Services.IsDemo && PreferencesFileExists();

    private void OnPreferencesChanged(object? sender, EventArgs e)
    {
        EventHandler? handlers;
        lock (_favoritesLock) handlers = _favoritesChanged;
        if (handlers is null) return;
        if (_favoritesFilter.Update(Preferences.ReadLatest(), IsFavoritesEditable())) handlers(this, EventArgs.Empty);
    }

    private static bool PreferencesFileExists()
    {
        try
        {
            return File.Exists(PathHelper.GetPreferencesPath());
        }
#pragma warning disable CA1031 // Unreadable path: treated as absent (read-only favorites).
        catch (Exception)
#pragma warning restore CA1031
        {
            return false;
        }
    }

    private static CurrencyCode ParseOr(string? text, CurrencyCode fallback) =>
        CurrencyCode.TryParse(text, out var code) ? code : fallback;

    /// <summary>Last write time and size of a file (absent: a fixed "missing" stamp; unreadable: always new).</summary>
    private readonly record struct FileStamp(long LastWriteTicks, long Length)
    {
        public static FileStamp Of(string path)
        {
            try
            {
                var info = new FileInfo(path);
                return info.Exists ? new FileStamp(info.LastWriteTimeUtc.Ticks, info.Length) : new FileStamp(0, -1);
            }
#pragma warning disable CA1031 // Unreadable: re-read each time (GetSettings falls back to the defaults).
            catch (Exception)
#pragma warning restore CA1031
            {
                return new FileStamp(DateTime.UtcNow.Ticks, -2);
            }
        }
    }
}
