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

    /// <summary>
    /// Source des taux (<see cref="RateSourceNames"/>). Null = Frankfurter : absente des anciens
    /// fichiers, ignorée et non réécrite par les anciennes versions (qui n'utilisent que Frankfurter).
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

    /// <summary>Longueur maximale conservée pour le nom de source lu dans le cache.</summary>
    private const int MaxSourceLength = 64;

    private readonly string _cacheFilePath;
    private readonly IRateProvider _rateProvider;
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

    /// <summary>
    /// Budget global d'un appel au fournisseur (conversion ou rafraîchissement), repli compris :
    /// au-delà, l'appel est annulé et le cache sert de repli (au lieu de cumuler les délais par requête).
    /// </summary>
    internal static readonly TimeSpan DefaultNetworkBudget = TimeSpan.FromSeconds(10);

    /// <summary>Budget effectif (modifiable par les tests).</summary>
    internal TimeSpan NetworkBudget { get; set; } = DefaultNetworkBudget;

    // Mode démo (DemoRateProvider) : taux gardés en mémoire ; le fichier de cache n'est ni lu ni écrit
    // (un vrai cache plus récent masquerait les taux figés et leur date, et la démo ne doit pas l'écraser).
    private readonly bool _isDemo;

    public CurrencyService() : this(PathHelper.GetCachePath())
    {
    }

    /// <summary>
    /// Chemin explicite du fichier de cache et dépendances injectables (tests unitaires).
    /// Paramètres null : Frankfurter avec repli fawazahmed0 (<see cref="FailoverRateProvider"/>),
    /// détection réseau Windows, horloge système. Un <paramref name="httpClient"/> fourni (pointant sur
    /// l'API Frankfurter v2) donne Frankfurter seul : le repli interrogerait d'autres hôtes.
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
    /// Fournisseur de taux injecté (tests unitaires, mode démo). Avec <see cref="DemoRateProvider"/>,
    /// le fichier de cache n'est ni lu ni écrit : taux et dates viennent de la démo, le vrai rates_all.json est intact.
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
        // État initial cohérent : un démarrage hors ligne affiche tout de suite Offline.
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

    /// <summary>
    /// Source des taux du cache partagé (<see cref="RateSourceNames.Frankfurter"/> ou
    /// <see cref="RateSourceNames.Fawaz"/>) ; Frankfurter pour un cache ancien ou vide.
    /// </summary>
    public string RatesSource
    {
        get
        {
            ReloadCacheIfFileChanged();
            return _globalCache.Source ?? RateSourceNames.Frankfurter;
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

    /// <summary>Nom de source lu dans le cache : null si absent, vide ou trop long (traité comme Frankfurter).</summary>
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
        if (_isDemo) return; // démo : taux figés en mémoire uniquement (voir _isDemo)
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
    /// Sans réseau ni écriture ; ne fait rien en mode démo. Déjà appelée par les lectures du cache
    /// (<see cref="GetCachedConversion"/>, <see cref="GetCachedRates"/>) ; publique pour qu'un lecteur puisse
    /// la déclencher explicitement, par ex. le résultat hors page de l'extension avant de juger la fraîcheur.
    /// </summary>
    public void ReloadCacheIfFileChanged()
    {
        if (_isDemo) return;
        if (GetCacheFileStampTicks() == Interlocked.Read(ref _cacheFileStampTicks)) return;
        LoadGlobalCache();
    }

    private async Task SaveCacheSafelyAsync(GlobalCache cache)
    {
        if (_isDemo) return; // taux figés de la démo : jamais sur disque

        await _fileLock.WaitAsync().ConfigureAwait(false);
        try
        {
            // UTC en mémoire, mais sérialisé en heure locale avec décalage (ex. 2026-11-29T18:00:00+01:00)
            // pour qu'une ancienne version (calculs en DateTime.Now) partageant le fichier reste juste.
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

        // Tous les taux en base EUR (Frankfurter : « rates », ou le repli fawazahmed0 en cas de panne),
        // dans le budget global : dépassé, le cache existant est conservé.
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

        // Nouveau dictionnaire construit à part, puis publié atomiquement.
        var newCache = new GlobalCache
        {
            // Démo : heure de récupération figée du fournisseur (« synced 2 min ago » reproductible).
            LastUpdate = _isDemo ? NormalizeToUtc(snapshot.FetchedAtUtc) : UtcNow,
            RatesDate = snapshot.RatesDate,
            Source = SanitizeSource(snapshot.Source)
        };
        newCache.Rates["EUR"] = 1.0;
        foreach (var (quote, rate) in snapshot.Rates)
        {
            if (string.IsNullOrWhiteSpace(quote) || !IsValidRate(rate)) continue;
            newCache.Rates[quote.Trim().ToUpperInvariant()] = rate;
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
    /// Rafraîchit le cache global seulement s'il est périmé (plus d'une heure, ou daté dans le futur) ;
    /// relit d'abord le fichier (l'autre process l'a peut-être rafraîchi) et rejoint un rafraîchissement
    /// en cours (un seul à la fois, même logique que <see cref="GetConversionAsync"/>).
    /// Cache frais : aucun appel réseau, renvoie <see cref="LastSyncStatus"/>.
    /// Cache périmé hors ligne : <see cref="SyncStatus.Offline"/> sans appel réseau, cache conservé.
    /// <paramref name="ct"/> n'annule que l'attente de l'appelant, pas le rafraîchissement partagé.
    /// </summary>
    public Task<SyncStatus> RefreshIfStaleAsync(CancellationToken ct = default)
    {
        ct.ThrowIfCancellationRequested();
        ReloadCacheIfFileChanged();
        var task = StartOrJoinRefresh(force: false) ?? Task.FromResult(_lastSyncStatus);
        return ct.CanBeCanceled ? task.WaitAsync(ct) : task;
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

        // Seuls des codes validés (3 à 5 lettres, connus) sont transmis au fournisseur de taux.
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
            // Budget global (repli compris) ; dépassé : OperationCanceledException, donc le cache ci-dessous.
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
                // Exposé en heure locale : l'App et l'extension comparent avec DateTime.Now.
                OfflineDate = cache.LastUpdate.ToLocalTime(),
                Source = RateSource.Cache,
                SourceName = cache.Source ?? RateSourceNames.Frankfurter,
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

    /// <summary>
    /// Taux croisés 1 <paramref name="from"/> = taux × devise, calculés depuis le cache partagé
    /// (liste des favorites : aucun appel réseau). Clés en majuscules (comparaison insensible à la casse).
    /// Codes de 3 à 5 lettres ASCII uniquement ; les devises invalides ou absentes du cache sont omises ;
    /// <paramref name="from"/> lui-même vaut 1 ; sans <paramref name="from"/> valide dans le cache, rien d'autre.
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
