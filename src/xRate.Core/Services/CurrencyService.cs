using System.Globalization;
using System.Net.Http.Json;
using System.Text.Json;
using System.Text.Json.Serialization.Metadata;
using System.Threading;
using Windows.Networking.Connectivity;
using xRate.Core.Currencies;
using xRate.Core.Helpers;
using xRate.Core.Models;

namespace xRate.Core.Services;

public class GlobalCache
{
    /// <summary>
    /// Date de dernière synchro. En mémoire : UTC. Sur disque : heure locale avec décalage
    /// (compatibilité avec les anciennes versions) ; reconvertie en UTC au chargement.
    /// </summary>
    public DateTime LastUpdate { get; set; }

    /// <summary>
    /// Date de publication la plus récente des taux renvoyés par /rates.
    /// Absente des anciens fichiers (null) ; ignorée par les anciennes versions.
    /// </summary>
    public DateOnly? RatesDate { get; set; }

    public Dictionary<string, double> Rates { get; set; } = new();
}

public class CurrencyService
{
    private static readonly HttpClient _defaultHttpClient = new()
    {
        BaseAddress = new Uri("https://api.frankfurter.dev/v2/"),
        Timeout = TimeSpan.FromSeconds(8)
    };

    private static readonly HashSet<string> _knownCodes = new(
        CurrencyMapper.SupportedCurrencies.Select(c => c.IsoCode),
        StringComparer.OrdinalIgnoreCase);

    private readonly string _cacheFilePath;
    private readonly HttpClient _httpClient;
    private readonly Func<bool> _isInternetAvailable;
    private readonly TimeProvider _timeProvider;

    // Instantané immuable : jamais modifié après publication, remplacé par assignation de référence.
    private volatile GlobalCache _globalCache = new();

    // Date de modification (UTC) du fichier de cache au dernier chargement / dernière écriture.
    private long _cacheFileStampTicks = long.MinValue;
    private readonly object _reloadLock = new();

    // Rafraîchissement en cours (un seul à la fois) : les appels concurrents le rejoignent.
    private readonly object _refreshGate = new();
    private Task<SyncStatus>? _inflightRefresh;
    private int _isRefreshingFlag;
    private DateTime _lastForcedRefreshUtc = DateTime.MinValue;

    private volatile SyncStatus _lastSyncStatus = SyncStatus.Ok;

    private static readonly SemaphoreSlim _fileLock = new(1, 1);
    private static readonly TimeSpan CacheExpiry = TimeSpan.FromHours(1);

    /// <summary>Tolérance d'horloge : au-delà, un horodatage dans le futur est considéré comme périmé.</summary>
    internal static readonly TimeSpan FutureTolerance = TimeSpan.FromMinutes(5);

    /// <summary>Délai minimal entre deux <see cref="ForceRefreshAsync"/> qui interrogent le réseau.</summary>
    internal static readonly TimeSpan ForceRefreshCooldown = TimeSpan.FromSeconds(30);

    public CurrencyService() : this(PathHelper.GetCachePath())
    {
    }

    /// <summary>
    /// Chemin explicite du fichier de cache et dépendances injectables (tests unitaires).
    /// Paramètres null : client HTTP partagé, détection réseau Windows, horloge système.
    /// </summary>
    internal CurrencyService(
        string cacheFilePath,
        HttpClient? httpClient = null,
        Func<bool>? isInternetAvailable = null,
        TimeProvider? timeProvider = null)
    {
        _cacheFilePath = cacheFilePath;
        _httpClient = httpClient ?? _defaultHttpClient;
        _isInternetAvailable = isInternetAvailable ?? IsInternetAvailable;
        _timeProvider = timeProvider ?? TimeProvider.System;
        // État initial cohérent : un démarrage hors ligne affiche tout de suite Offline.
        _lastSyncStatus = _isInternetAvailable() ? SyncStatus.Ok : SyncStatus.Offline;
        LoadGlobalCache();
    }

    /// <summary>
    /// Levé au début et à la fin de chaque rafraîchissement du cache global, ainsi que lorsque
    /// <see cref="LastSyncStatus"/> change en dehors d'un rafraîchissement (ex. perte de connexion
    /// détectée pendant une conversion). Peut être levé depuis n'importe quel thread (souvent le
    /// pool de threads) : l'UI doit repasser sur son thread (DispatcherQueue) avant de se mettre à jour.
    /// Les exceptions levées par les abonnés sont ignorées.
    /// </summary>
    public event EventHandler? SyncStateChanged;

    /// <summary>Résultat de la dernière tentative de contact de l'API (Ok tant que rien n'a échoué).</summary>
    public SyncStatus LastSyncStatus => _lastSyncStatus;

    /// <summary>Date (UTC) de la dernière synchro du cache partagé, par ce process ou l'autre ; null si jamais synchronisé.</summary>
    public DateTime? LastSyncUtc
    {
        get
        {
            ReloadCacheIfFileChanged();
            return ToNullableUtc(_globalCache.LastUpdate);
        }
    }

    /// <summary>Date de publication des taux du cache partagé ; null si inconnue (ancien cache).</summary>
    public DateOnly? RatesDate
    {
        get
        {
            ReloadCacheIfFileChanged();
            return _globalCache.RatesDate;
        }
    }

    /// <summary>True pendant un rafraîchissement du cache global.</summary>
    public bool IsSyncing => Volatile.Read(ref _isRefreshingFlag) == 1;

    /// <summary>
    /// Source optionnelle de codes connus en plus de la liste statique (ex. catalogue chargé depuis l'API :
    /// <c>CurrencyService.KnownCodesProvider = code => catalog.TryGet(code, out _);</c>).
    /// Reçoit un code déjà normalisé (3 à 5 lettres ASCII majuscules). Null par défaut ; une exception
    /// levée par le fournisseur est traitée comme « inconnu ».
    /// </summary>
    public static Func<string, bool>? KnownCodesProvider { get; set; }

    /// <summary>
    /// Code de 3 à 5 lettres ASCII (sans espace, voir <see cref="CurrencyCode"/>) présent dans
    /// <see cref="CurrencyMapper.SupportedCurrencies"/> ou reconnu par <see cref="KnownCodesProvider"/>.
    /// </summary>
    public static bool IsValidCurrencyCode(string? code)
    {
        if (!CurrencyCode.TryParse(code, out var parsed)) return false;
        // TryParse tolère les espaces autour : ici on les refuse (le code part tel quel dans l'URL).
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
        // Ancien cache écrit avec DateTime.Now : Local (offset sérialisé) ou Unspecified (heure locale supposée).
        _ => value == DateTime.MinValue ? DateTime.SpecifyKind(value, DateTimeKind.Utc) : value.ToUniversalTime()
    };

    /// <summary>Date la plus récente des réponses /rates (format yyyy-MM-dd), ou null.</summary>
    private static DateOnly? LatestRatesDate(IEnumerable<RateResponse> rates)
    {
        DateOnly? latest = null;
        foreach (var item in rates)
        {
            if (DateOnly.TryParseExact(item.Date, "yyyy-MM-dd", CultureInfo.InvariantCulture, DateTimeStyles.None, out var date)
                && (latest is null || date > latest))
            {
                latest = date;
            }
        }
        return latest;
    }

    private static GlobalCache Sanitize(GlobalCache? raw)
    {
        var clean = new GlobalCache
        {
            LastUpdate = NormalizeToUtc(raw?.LastUpdate ?? DateTime.MinValue),
            RatesDate = raw?.RatesDate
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
    /// Publie <paramref name="candidate"/> sauf s'il est plus ancien que l'instantané en mémoire
    /// (règle « ne jamais régresser »), sauf si l'instantané courant est daté dans le futur au-delà
    /// de <see cref="FutureTolerance"/> (horloge décalée). L'appelant doit détenir <see cref="_reloadLock"/>.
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
    /// Vérification légère (date de modification du fichier) : relit le cache uniquement
    /// s'il a été modifié par un autre process (app ou extension) depuis le dernier chargement.
    /// </summary>
    private void ReloadCacheIfFileChanged()
    {
        if (GetCacheFileStampTicks() == Interlocked.Read(ref _cacheFileStampTicks)) return;
        LoadGlobalCache();
    }

    private async Task SaveCacheSafelyAsync(GlobalCache cache)
    {
        await _fileLock.WaitAsync().ConfigureAwait(false);
        try
        {
            // UTC en mémoire, mais sérialisé en heure locale avec décalage (ex. 2026-11-29T18:00:00+01:00)
            // pour qu'une ancienne version (calculs en DateTime.Now) partageant le fichier reste juste.
            var onDisk = new GlobalCache
            {
                LastUpdate = cache.LastUpdate.ToLocalTime(),
                RatesDate = cache.RatesDate,
                Rates = cache.Rates
            };
            var json = JsonSerializer.Serialize(onDisk, CurrencyContext.Default.GlobalCache);

            var writtenStampUtc = await AtomicFile.WriteAllTextAsync(_cacheFilePath, json).ConfigureAwait(false);
            if (writtenStampUtc.HasValue)
            {
                // Notre propre écriture : date relevée sur le fichier temporaire avant le Move
                // (conservée par le renommage), donc inutile de relire le fichier.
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

    private static bool IsInternetAvailable()
    {
        try
        {
            var profile = NetworkInformation.GetInternetConnectionProfile();
            return profile != null && profile.GetNetworkConnectivityLevel() == NetworkConnectivityLevel.InternetAccess;
        }
        catch { return false; }
    }

    private bool IsFresh(GlobalCache cache)
    {
        var age = UtcNow - cache.LastUpdate;
        // Horodatage dans le futur au-delà de la tolérance (horloge décalée) : périmé.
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

    /// <summary>Met à jour le statut hors rafraîchissement ; lève l'événement s'il change.</summary>
    private void SetStatusOutsideRefresh(SyncStatus status)
    {
        if (_lastSyncStatus == status) return;
        _lastSyncStatus = status;
        RaiseSyncStateChanged();
    }

    /// <summary>
    /// Démarre un rafraîchissement ou rejoint celui déjà en cours (un seul à la fois).
    /// Renvoie null si <paramref name="force"/> est faux et que le cache est encore frais.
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
                // Anti-rebond seulement après un succès : après Offline/Error, l'utilisateur peut réessayer.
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
            // Exécuté sur le pool de threads : l'appelant (qui détient _refreshGate) est libéré avant
            // la levée de l'événement ; la fin du rafraîchissement attend ce verrou, donc
            // _inflightRefresh est toujours assigné avant d'être remis à null.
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

        using var response = await _httpClient.GetAsync("rates").ConfigureAwait(false);
        if (!response.IsSuccessStatusCode) return SyncStatus.Error;

        var data = await response.Content.ReadFromJsonAsync(CurrencyContext.Default.RateResponseArray).ConfigureAwait(false);
        if (data == null) return SyncStatus.Error;

        // Nouveau dictionnaire construit à part, puis publié atomiquement.
        var newCache = new GlobalCache { LastUpdate = UtcNow, RatesDate = LatestRatesDate(data) };
        newCache.Rates["EUR"] = 1.0;
        foreach (var item in data)
        {
            if (string.IsNullOrWhiteSpace(item.Quote) || !IsValidRate(item.Rate)) continue;
            newCache.Rates[item.Quote.Trim().ToUpperInvariant()] = item.Rate;
        }

        // Réponse vide ou sans taux valide (seul EUR) : on garde le cache existant.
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
        // L'autre process a peut-être déjà rafraîchi le fichier : on le relit avant de décider.
        ReloadCacheIfFileChanged();
        var task = StartOrJoinRefresh(force: false);
        if (task != null) await task.ConfigureAwait(false);
    }

    /// <summary>
    /// Rafraîchit le cache global sans tenir compte de sa fraîcheur.
    /// Si un rafraîchissement est déjà en cours, l'attend et renvoie son statut.
    /// Si un forçage réussi (statut Ok) a eu lieu il y a moins de 30 s, renvoie le statut courant
    /// sans appel réseau ; après un statut Offline ou Error, un nouvel essai est toujours permis.
    /// <paramref name="ct"/> n'annule que l'attente de l'appelant, pas le rafraîchissement partagé.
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

        // Seuls des codes validés (3 lettres, connus) sont insérés dans l'URL de l'API.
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
            var url = $"rates?base={baseCurrency}&quotes={quoteCurrency}";
            using var response = await _httpClient.GetAsync(url).ConfigureAwait(false);

            if (response.IsSuccessStatusCode)
            {
                var data = await response.Content.ReadFromJsonAsync(CurrencyContext.Default.RateResponseArray).ConfigureAwait(false);
                var validRates = data?.Where(r => IsValidRate(r.Rate)).ToArray();

                if (validRates is { Length: > 0 })
                {
                    if (!IsSyncing) SetStatusOutsideRefresh(SyncStatus.Ok);
                    _ = RefreshGlobalCacheIfNeededAsync();
                    return new ConversionResult
                    {
                        Rates = validRates,
                        IsOffline = false,
                        Source = RateSource.Live,
                        RatesDate = LatestRatesDate(validRates),
                        FetchedAtUtc = UtcNow,
                        Status = SyncStatus.Ok
                    };
                }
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
                // Exposé en heure locale : l'App et l'extension comparent avec DateTime.Now.
                OfflineDate = cache.LastUpdate.ToLocalTime(),
                Source = RateSource.Cache,
                RatesDate = cache.RatesDate,
                FetchedAtUtc = ToNullableUtc(cache.LastUpdate),
                Status = status
            };
        }
        return null;
    }

    /// <summary>
    /// Conversion depuis le cache uniquement (aucun appel réseau).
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
}
