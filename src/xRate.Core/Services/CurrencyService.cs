using System.Globalization;
using System.Text.Json;
using System.Text.Json.Serialization;
using System.Threading;
using xRate.Core.Currencies;
using xRate.Core.Helpers;
using xRate.Core.Models;
using xRate.Core.Rates;

namespace xRate.Core.Services;

public class GlobalCache
{
    /// <summary>
    /// Date of the last sync. In memory: UTC. On disk: local time with offset
    /// (compatibility with older versions); converted back to UTC on load.
    /// </summary>
    public DateTime LastUpdate { get; set; }

    /// <summary>
    /// Most recent publication date of the rates returned by /rates.
    /// Absent from old files (null); ignored by older versions.
    /// </summary>
    public DateOnly? RatesDate { get; set; }

    public Dictionary<string, double> Rates { get; set; } = new();

    /// <summary>
    /// Rate source (<see cref="RateSourceNames"/>). Null = Frankfurter: absent from old
    /// files, ignored and not rewritten by older versions (which only use Frankfurter).
    /// </summary>
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public string? Source { get; set; }
}

public class CurrencyService : IRatesService
{
    private static readonly HashSet<string> _knownCodes = new(
        CurrencyMapper.SupportedCurrencies.Select(c => c.IsoCode),
        StringComparer.OrdinalIgnoreCase);

    private static readonly CurrencyCode Eur = CurrencyCode.Parse("EUR");

    /// <summary>Maximum length kept for the source name read from the cache.</summary>
    private const int MaxSourceLength = 64;

    private readonly string _cacheFilePath;
    private readonly IRateProvider _rateProvider;
    private readonly Func<bool> _isInternetAvailable;
    private readonly TimeProvider _timeProvider;

    // Immutable snapshot: never modified after publication, replaced by reference assignment.
    private volatile GlobalCache _globalCache = new();

    // Modification date (UTC) of the cache file at the last load / last write.
    private long _cacheFileStampTicks = long.MinValue;
    private readonly object _reloadLock = new();

    // Refresh in progress (one at a time): concurrent calls join it.
    private readonly object _refreshGate = new();
    private Task<SyncStatus>? _inflightRefresh;
    private int _isRefreshingFlag;
    private DateTime _lastForcedRefreshUtc = DateTime.MinValue;

    private volatile SyncStatus _lastSyncStatus = SyncStatus.Ok;

    private static readonly SemaphoreSlim _fileLock = new(1, 1);
    private static readonly TimeSpan CacheExpiry = TimeSpan.FromHours(1);

    /// <summary>Clock tolerance: beyond it, a timestamp in the future is considered stale.</summary>
    internal static readonly TimeSpan FutureTolerance = TimeSpan.FromMinutes(5);

    /// <summary>Minimum delay between two <see cref="ForceRefreshAsync"/> calls that hit the network.</summary>
    internal static readonly TimeSpan ForceRefreshCooldown = TimeSpan.FromSeconds(30);

    /// <summary>
    /// Overall budget of one provider call (conversion or refresh), fallback included:
    /// beyond it, the call is cancelled and the cache is the fallback (instead of adding up per-request delays).
    /// </summary>
    internal static readonly TimeSpan DefaultNetworkBudget = TimeSpan.FromSeconds(10);

    /// <summary>Effective budget (can be changed by tests).</summary>
    internal TimeSpan NetworkBudget { get; set; } = DefaultNetworkBudget;

    // Demo mode (DemoRateProvider): rates kept in memory; the cache file is neither read nor written
    // (a newer real cache would hide the frozen rates and their date, and the demo must not overwrite it).
    private readonly bool _isDemo;

    public CurrencyService() : this(PathHelper.GetCachePath())
    {
    }

    /// <summary>
    /// Explicit cache file path and injectable dependencies (unit tests).
    /// Null parameters: Frankfurter with fawazahmed0 fallback (<see cref="FailoverRateProvider"/>),
    /// Windows network detection, system clock. A supplied <paramref name="httpClient"/> (pointing at
    /// the Frankfurter v2 API) gives Frankfurter alone: the fallback would query other hosts.
    /// </summary>
    internal CurrencyService(
        string cacheFilePath,
        HttpClient? httpClient = null,
        Func<bool>? isInternetAvailable = null,
        TimeProvider? timeProvider = null)
        : this(cacheFilePath, CreateDefaultProvider(httpClient, isInternetAvailable, timeProvider), isInternetAvailable, timeProvider)
    {
    }

    /// <summary>
    /// Injected rate provider (unit tests, demo mode). With <see cref="DemoRateProvider"/>,
    /// the cache file is neither read nor written: rates and dates come from the demo, the real rates_all.json is untouched.
    /// </summary>
    internal CurrencyService(
        string cacheFilePath,
        IRateProvider rateProvider,
        Func<bool>? isInternetAvailable = null,
        TimeProvider? timeProvider = null)
    {
        ArgumentNullException.ThrowIfNull(rateProvider);
        _cacheFilePath = cacheFilePath;
        _rateProvider = rateProvider;
        _isDemo = rateProvider is DemoRateProvider;
        _isInternetAvailable = isInternetAvailable ?? NetworkStatus.IsInternetAvailable;
        _timeProvider = timeProvider ?? TimeProvider.System;
        // Consistent initial state: starting offline shows Offline right away.
        _lastSyncStatus = _isInternetAvailable() ? SyncStatus.Ok : SyncStatus.Offline;
        LoadGlobalCache();
    }

    private static IRateProvider CreateDefaultProvider(HttpClient? httpClient, Func<bool>? isInternetAvailable, TimeProvider? timeProvider)
    {
        if (httpClient != null) return new FrankfurterProvider(httpClient, timeProvider);
        return new FailoverRateProvider(
            new FrankfurterProvider(null, timeProvider),
            new FawazProvider(null, timeProvider),
            isInternetAvailable,
            timeProvider);
    }

    /// <summary>
    /// Raised at the start and end of each refresh of the global cache, and when
    /// <see cref="LastSyncStatus"/> changes outside a refresh (e.g. connection loss
    /// detected during a conversion). May be raised from any thread (often the
    /// thread pool): the UI must switch back to its own thread (DispatcherQueue) before updating.
    /// Exceptions thrown by subscribers are ignored.
    /// </summary>
    public event EventHandler? SyncStateChanged;

    /// <summary>Result of the last attempt to contact the API (Ok as long as nothing has failed).</summary>
    public SyncStatus LastSyncStatus => _lastSyncStatus;

    /// <summary>Date (UTC) of the last sync of the shared cache, by this process or the other; null if never synced.</summary>
    public DateTime? LastSyncUtc
    {
        get
        {
            ReloadCacheIfFileChanged();
            return ToNullableUtc(_globalCache.LastUpdate);
        }
    }

    /// <summary>Publication date of the shared cache rates; null if unknown (old cache).</summary>
    public DateOnly? RatesDate
    {
        get
        {
            ReloadCacheIfFileChanged();
            return RatesDateGuard.ClampToToday(_globalCache.RatesDate, _timeProvider);
        }
    }

    /// <summary>
    /// Rate source of the shared cache (<see cref="RateSourceNames.Frankfurter"/> or
    /// <see cref="RateSourceNames.Fawaz"/>); Frankfurter for an old or empty cache.
    /// </summary>
    public string RatesSource
    {
        get
        {
            ReloadCacheIfFileChanged();
            return _globalCache.Source ?? RateSourceNames.Frankfurter;
        }
    }

    /// <summary>True while the global cache is being refreshed.</summary>
    public bool IsSyncing => Volatile.Read(ref _isRefreshingFlag) == 1;

    /// <summary>
    /// Optional source of known codes in addition to the static list (e.g. catalog loaded from the API:
    /// <c>CurrencyService.KnownCodesProvider = code => catalog.TryGet(code, out _);</c>).
    /// Receives an already normalized code (3 to 5 uppercase ASCII letters). Null by default; an exception
    /// thrown by the provider is treated as "unknown".
    /// </summary>
    public static Func<string, bool>? KnownCodesProvider { get; set; }

    /// <summary>
    /// Code of 3 to 5 ASCII letters (no spaces, see <see cref="CurrencyCode"/>) present in
    /// <see cref="CurrencyMapper.SupportedCurrencies"/> or recognized by <see cref="KnownCodesProvider"/>.
    /// </summary>
    public static bool IsValidCurrencyCode(string? code)
    {
        if (!CurrencyCode.TryParse(code, out var parsed)) return false;
        // TryParse tolerates surrounding spaces: here they are rejected (the code goes as is into the URL).
        if (parsed.Value.Length != code.Length) return false;
        if (_knownCodes.Contains(parsed.Value)) return true;

        var provider = KnownCodesProvider;
        if (provider is null) return false;
        try
        {
            return provider(parsed.Value);
        }
        catch (Exception ex)
        {
            System.Diagnostics.Debug.WriteLine($"KnownCodesProvider failed: {ex.Message}");
            return false;
        }
    }

    private static bool IsValidRate(double rate) => double.IsFinite(rate) && rate > 0;

    private DateTime UtcNow => _timeProvider.GetUtcNow().UtcDateTime;

    private static DateTime? ToNullableUtc(DateTime value) => value == DateTime.MinValue ? null : value;

    private static DateTime NormalizeToUtc(DateTime value) => value.Kind switch
    {
        DateTimeKind.Utc => value,
        // Old cache written with DateTime.Now: Local (serialized offset) or Unspecified (local time assumed).
        _ => value == DateTime.MinValue ? DateTime.SpecifyKind(value, DateTimeKind.Utc) : value.ToUniversalTime()
    };

    /// <summary>Source name read from the cache: null if absent, empty or too long (treated as Frankfurter).</summary>
    private static string? SanitizeSource(string? source)
    {
        var trimmed = source?.Trim();
        return string.IsNullOrEmpty(trimmed) || trimmed.Length > MaxSourceLength ? null : trimmed;
    }

    private static GlobalCache Sanitize(GlobalCache? raw)
    {
        var clean = new GlobalCache
        {
            LastUpdate = NormalizeToUtc(raw?.LastUpdate ?? DateTime.MinValue),
            RatesDate = raw?.RatesDate,
            Source = SanitizeSource(raw?.Source)
        };
        if (raw?.Rates == null) return clean;

        foreach (var (code, rate) in raw.Rates)
        {
            if (string.IsNullOrWhiteSpace(code) || !IsValidRate(rate)) continue;
            clean.Rates[code.Trim().ToUpperInvariant()] = rate;
        }
        return clean;
    }

    private long GetCacheFileStampTicks()
    {
        try
        {
            return File.Exists(_cacheFilePath) ? File.GetLastWriteTimeUtc(_cacheFilePath).Ticks : long.MinValue;
        }
        catch
        {
            return Interlocked.Read(ref _cacheFileStampTicks);
        }
    }

    private void LoadGlobalCache()
    {
        if (_isDemo) return; // demo: frozen rates in memory only (see _isDemo)
        lock (_reloadLock)
        {
            long stamp = GetCacheFileStampTicks();

            if (!AtomicFile.TryReadAllText(_cacheFilePath, out var json))
            {
                Interlocked.Exchange(ref _cacheFileStampTicks, stamp);
                return;
            }

            try
            {
                var loaded = Sanitize(JsonSerializer.Deserialize(json, CurrencyContext.Default.GlobalCache));
                PublishIfNotOlder_NoLock(loaded);
            }
            catch (Exception ex)
            {
                System.Diagnostics.Debug.WriteLine($"Error loading cache: {ex.Message}");
            }

            Interlocked.Exchange(ref _cacheFileStampTicks, stamp);
        }
    }

    /// <summary>
    /// Publishes <paramref name="candidate"/> unless it is older than the in-memory snapshot
    /// ("never regress" rule), or unless the current snapshot is dated in the future beyond
    /// <see cref="FutureTolerance"/> (skewed clock). The caller must hold <see cref="_reloadLock"/>.
    /// </summary>
    private bool PublishIfNotOlder_NoLock(GlobalCache candidate)
    {
        var current = _globalCache;
        bool currentInFuture = current.LastUpdate > UtcNow + FutureTolerance;
        if (current.Rates.Count > 0 && !currentInFuture && candidate.LastUpdate < current.LastUpdate) return false;
        _globalCache = candidate;
        return true;
    }

    /// <summary>
    /// Lightweight check (file modification date): reloads the cache only
    /// if it was modified by another process (app or extension) since the last load.
    /// No network and no write; does nothing in demo mode. Already called by the cache reads
    /// (<see cref="GetCachedConversion"/>, <see cref="GetCachedRates"/>); public so a reader can
    /// trigger it explicitly, e.g. the extension's out-of-page result before judging freshness.
    /// </summary>
    public void ReloadCacheIfFileChanged()
    {
        if (_isDemo) return;
        if (GetCacheFileStampTicks() == Interlocked.Read(ref _cacheFileStampTicks)) return;
        LoadGlobalCache();
    }

    private async Task SaveCacheSafelyAsync(GlobalCache cache)
    {
        if (_isDemo) return; // frozen demo rates: never on disk

        await _fileLock.WaitAsync().ConfigureAwait(false);
        try
        {
            // UTC in memory, but serialized as local time with offset (e.g. 2026-11-29T18:00:00+01:00)
            // so that an older version (computing with DateTime.Now) sharing the file stays correct.
            var onDisk = new GlobalCache
            {
                LastUpdate = cache.LastUpdate.ToLocalTime(),
                RatesDate = cache.RatesDate,
                Rates = cache.Rates,
                Source = cache.Source
            };
            var json = JsonSerializer.Serialize(onDisk, CurrencyContext.Default.GlobalCache);

            var writtenStampUtc = await AtomicFile.WriteAllTextAsync(_cacheFilePath, json).ConfigureAwait(false);
            if (writtenStampUtc.HasValue)
            {
                // Our own write: date taken from the temporary file before the Move
                // (preserved by the rename), so there is no need to re-read the file.
                Interlocked.Exchange(ref _cacheFileStampTicks, writtenStampUtc.Value.Ticks);
            }
        }
        catch (Exception ex)
        {
            System.Diagnostics.Debug.WriteLine($"Error saving cache: {ex.Message}");
        }
        finally
        {
            _fileLock.Release();
        }
    }

    private bool IsFresh(GlobalCache cache)
    {
        var age = UtcNow - cache.LastUpdate;
        // Timestamp in the future beyond the tolerance (skewed clock): stale.
        return age >= -FutureTolerance && age < CacheExpiry;
    }

    private void RaiseSyncStateChanged()
    {
        var handler = SyncStateChanged;
        if (handler == null) return;

        foreach (EventHandler subscriber in handler.GetInvocationList())
        {
            try
            {
                subscriber(this, EventArgs.Empty);
            }
            catch (Exception ex)
            {
                System.Diagnostics.Debug.WriteLine($"SyncStateChanged handler failed: {ex.Message}");
            }
        }
    }

    /// <summary>Updates the status outside a refresh; raises the event if it changes.</summary>
    private void SetStatusOutsideRefresh(SyncStatus status)
    {
        if (_lastSyncStatus == status) return;
        _lastSyncStatus = status;
        RaiseSyncStateChanged();
    }

    /// <summary>
    /// Starts a refresh or joins the one already in progress (one at a time).
    /// Returns null if <paramref name="force"/> is false and the cache is still fresh.
    /// </summary>
    private Task<SyncStatus>? StartOrJoinRefresh(bool force)
    {
        lock (_refreshGate)
        {
            if (_inflightRefresh != null) return _inflightRefresh;

            if (force)
            {
                var now = UtcNow;
                var sinceLastForce = now - _lastForcedRefreshUtc;
                // Debounce only after a success: after Offline/Error, the user can retry.
                if (_lastSyncStatus == SyncStatus.Ok
                    && sinceLastForce >= TimeSpan.Zero && sinceLastForce < ForceRefreshCooldown)
                    return Task.FromResult(_lastSyncStatus);
                _lastForcedRefreshUtc = now;
            }
            else if (IsFresh(_globalCache))
            {
                return null;
            }

            Volatile.Write(ref _isRefreshingFlag, 1);
            // Runs on the thread pool: the caller (which holds _refreshGate) is released before
            // the event is raised; the end of the refresh waits for this lock, so
            // _inflightRefresh is always assigned before being reset to null.
            var task = Task.Run(RunRefreshAsync);
            _inflightRefresh = task;
            return task;
        }
    }

    private async Task<SyncStatus> RunRefreshAsync()
    {
        RaiseSyncStateChanged();

        var status = SyncStatus.Error;
        try
        {
            status = await FetchAndPublishGlobalCacheAsync().ConfigureAwait(false);
        }
        catch (Exception ex)
        {
            System.Diagnostics.Debug.WriteLine($"Cache refresh failed: {ex.Message}");
            status = SyncStatus.Error;
        }
        finally
        {
            _lastSyncStatus = status;
            lock (_refreshGate)
            {
                _inflightRefresh = null;
                Volatile.Write(ref _isRefreshingFlag, 0);
            }
            RaiseSyncStateChanged();
        }
        return status;
    }

    private async Task<SyncStatus> FetchAndPublishGlobalCacheAsync()
    {
        if (!_isInternetAvailable()) return SyncStatus.Offline;

        // All rates in EUR base (Frankfurter: "rates", or the fawazahmed0 fallback on failure),
        // within the global budget: if exceeded, the existing cache is kept.
        RateSnapshot? snapshot;
        using (var budget = new CancellationTokenSource(NetworkBudget))
        {
            try
            {
                snapshot = await _rateProvider.GetLatestAsync(Eur, null, budget.Token).ConfigureAwait(false);
            }
            catch (OperationCanceledException) when (budget.IsCancellationRequested)
            {
                System.Diagnostics.Debug.WriteLine("Cache refresh exceeded the network budget.");
                return SyncStatus.Error;
            }
        }
        if (snapshot == null || snapshot.Base != Eur) return SyncStatus.Error;

        // New dictionary built separately, then published atomically.
        var newCache = new GlobalCache
        {
            // Demo: frozen fetch time from the provider (reproducible "synced 2 min ago").
            LastUpdate = _isDemo ? NormalizeToUtc(snapshot.FetchedAtUtc) : UtcNow,
            RatesDate = RatesDateGuard.ClampToToday(snapshot.RatesDate, _timeProvider),
            Source = SanitizeSource(snapshot.Source)
        };
        newCache.Rates["EUR"] = 1.0;
        foreach (var (quote, rate) in snapshot.Rates)
        {
            if (string.IsNullOrWhiteSpace(quote) || !IsValidRate(rate)) continue;
            newCache.Rates[quote.Trim().ToUpperInvariant()] = rate;
        }

        // Empty response or no valid rate (only EUR): keep the existing cache.
        if (newCache.Rates.Count <= 1) return SyncStatus.Error;

        bool published;
        lock (_reloadLock)
        {
            published = PublishIfNotOlder_NoLock(newCache);
        }

        if (published) await SaveCacheSafelyAsync(newCache).ConfigureAwait(false);
        return SyncStatus.Ok;
    }

    private async Task RefreshGlobalCacheIfNeededAsync()
    {
        // The other process may have already refreshed the file: re-read it before deciding.
        ReloadCacheIfFileChanged();
        var task = StartOrJoinRefresh(force: false);
        if (task != null) await task.ConfigureAwait(false);
    }

    /// <summary>
    /// Refreshes the global cache only if it is stale (more than one hour old, or dated in the future);
    /// first re-reads the file (the other process may have refreshed it) and joins a refresh
    /// in progress (one at a time, same logic as <see cref="GetConversionAsync"/>).
    /// Fresh cache: no network call, returns <see cref="LastSyncStatus"/>.
    /// Stale cache while offline: <see cref="SyncStatus.Offline"/> without a network call, cache kept.
    /// <paramref name="ct"/> only cancels the caller's wait, not the shared refresh.
    /// </summary>
    public Task<SyncStatus> RefreshIfStaleAsync(CancellationToken ct = default)
    {
        ct.ThrowIfCancellationRequested();
        ReloadCacheIfFileChanged();
        var task = StartOrJoinRefresh(force: false) ?? Task.FromResult(_lastSyncStatus);
        return ct.CanBeCanceled ? task.WaitAsync(ct) : task;
    }

    /// <summary>
    /// Refreshes the global cache regardless of its freshness.
    /// If a refresh is already in progress, waits for it and returns its status.
    /// If a successful force (status Ok) happened less than 30 s ago, returns the current status
    /// without a network call; after an Offline or Error status, a new attempt is always allowed.
    /// <paramref name="ct"/> only cancels the caller's wait, not the shared refresh.
    /// </summary>
    public Task<SyncStatus> ForceRefreshAsync(CancellationToken ct = default)
    {
        ct.ThrowIfCancellationRequested();
        ReloadCacheIfFileChanged();
        var task = StartOrJoinRefresh(force: true) ?? Task.FromResult(_lastSyncStatus);
        return ct.CanBeCanceled ? task.WaitAsync(ct) : task;
    }

    private static ConversionResult CreateIdentityResult(string quoteCurrency, bool isOffline) => new()
    {
        Rates = [new RateResponse { Rate = 1.0, Quote = quoteCurrency }],
        IsOffline = isOffline,
        OfflineDate = isOffline ? DateTime.Now : null,
        Source = RateSource.Identity,
        Status = SyncStatus.Ok
    };

    public async Task<ConversionResult?> GetConversionAsync(string from, string to)
    {
        var baseCurrency = from.ToUpperInvariant().Trim();
        var quoteCurrency = to.ToUpperInvariant().Trim();

        if (baseCurrency == quoteCurrency)
        {
            return CreateIdentityResult(quoteCurrency, isOffline: false);
        }

        // Only validated codes (3 to 5 letters, known) are passed to the rate provider.
        if (!IsValidCurrencyCode(baseCurrency) || !IsValidCurrencyCode(quoteCurrency))
        {
            return CalculateFromCache(baseCurrency, quoteCurrency, SyncStatus.Ok);
        }

        if (!_isInternetAvailable())
        {
            SetStatusOutsideRefresh(SyncStatus.Offline);
            return CalculateFromCache(baseCurrency, quoteCurrency, SyncStatus.Offline);
        }

        try
        {
            var baseCode = CurrencyCode.Parse(baseCurrency);
            // Overall budget (fallback included); if exceeded: OperationCanceledException, hence the cache below.
            using var budget = new CancellationTokenSource(NetworkBudget);
            var snapshot = await _rateProvider
                .GetLatestAsync(baseCode, [CurrencyCode.Parse(quoteCurrency)], budget.Token)
                .ConfigureAwait(false);

            if (snapshot != null && snapshot.Rates.TryGetValue(quoteCurrency, out double rate) && IsValidRate(rate))
            {
                if (!IsSyncing) SetStatusOutsideRefresh(SyncStatus.Ok);
                _ = RefreshGlobalCacheIfNeededAsync();
                return new ConversionResult
                {
                    Rates =
                    [
                        new RateResponse
                        {
                            Date = snapshot.RatesDate?.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture) ?? string.Empty,
                            Base = baseCurrency,
                            Quote = quoteCurrency,
                            Rate = rate
                        }
                    ],
                    IsOffline = false,
                    Source = RateSource.Live,
                    SourceName = SanitizeSource(snapshot.Source) ?? SanitizeSource(_rateProvider.Name),
                    RatesDate = snapshot.RatesDate,
                    FetchedAtUtc = UtcNow,
                    Status = SyncStatus.Ok
                };
            }

            if (!IsSyncing) SetStatusOutsideRefresh(SyncStatus.Error);
            return CalculateFromCache(baseCurrency, quoteCurrency, SyncStatus.Error);
        }
        catch (Exception ex)
        {
            System.Diagnostics.Debug.WriteLine($"Conversion request failed: {ex.Message}");
            if (!IsSyncing) SetStatusOutsideRefresh(SyncStatus.Error);
            return CalculateFromCache(baseCurrency, quoteCurrency, SyncStatus.Error);
        }
    }

    private ConversionResult? CalculateFromCache(string from, string to, SyncStatus status)
    {
        ReloadCacheIfFileChanged();
        var cache = _globalCache;

        if (cache.Rates.TryGetValue(from, out double rateFrom) &&
            cache.Rates.TryGetValue(to, out double rateTo))
        {
            double crossRate = rateTo / rateFrom;
            if (!IsValidRate(crossRate)) return null;

            return new ConversionResult
            {
                Rates = [new RateResponse { Quote = to, Rate = crossRate }],
                IsOffline = true,
                // Exposed in local time: the App and the extension compare against DateTime.Now.
                OfflineDate = cache.LastUpdate.ToLocalTime(),
                Source = RateSource.Cache,
                SourceName = cache.Source ?? RateSourceNames.Frankfurter,
                RatesDate = RatesDateGuard.ClampToToday(cache.RatesDate, _timeProvider),
                FetchedAtUtc = ToNullableUtc(cache.LastUpdate),
                Status = status
            };
        }
        return null;
    }

    /// <summary>
    /// Conversion from the cache only (no network call).
    /// <see cref="ConversionResult.Status"/> reprend <see cref="LastSyncStatus"/>.
    /// </summary>
    public ConversionResult? GetCachedConversion(string from, string to)
    {
        var baseCurrency = from.ToUpperInvariant().Trim();
        var quoteCurrency = to.ToUpperInvariant().Trim();

        if (baseCurrency == quoteCurrency)
        {
            return CreateIdentityResult(quoteCurrency, isOffline: true);
        }

        return CalculateFromCache(baseCurrency, quoteCurrency, _lastSyncStatus);
    }

    /// <summary>
    /// Cross rates 1 <paramref name="from"/> = rate × currency, computed from the shared cache
    /// (favorites list: no network call). Keys are uppercase (case-insensitive comparison).
    /// Codes of 3 to 5 ASCII letters only; invalid currencies or ones missing from the cache are omitted;
    /// <paramref name="from"/> itself is 1; without a valid <paramref name="from"/> in the cache, nothing else.
    /// </summary>
    public IReadOnlyDictionary<string, double> GetCachedRates(string from, IReadOnlyCollection<string> quotes)
    {
        var result = new Dictionary<string, double>(StringComparer.OrdinalIgnoreCase);
        if (quotes is null || !CurrencyCode.TryParse(from, out var baseCode)) return result;

        ReloadCacheIfFileChanged();
        var cache = _globalCache;
        bool hasBase = cache.Rates.TryGetValue(baseCode.Value, out double rateFrom) && IsValidRate(rateFrom);

        foreach (var quote in quotes)
        {
            if (!CurrencyCode.TryParse(quote, out var quoteCode)) continue;
            if (quoteCode == baseCode)
            {
                result[quoteCode.Value] = 1.0;
                continue;
            }
            if (!hasBase || !cache.Rates.TryGetValue(quoteCode.Value, out double rateTo)) continue;

            double cross = rateTo / rateFrom;
            if (IsValidRate(cross)) result[quoteCode.Value] = cross;
        }
        return result;
    }
}
