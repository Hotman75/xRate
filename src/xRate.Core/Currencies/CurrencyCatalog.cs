using System.Text.Json;
using xRate.Core.Helpers;

namespace xRate.Core.Currencies;

/// <summary>
/// Currency catalog. Sources by priority:
/// 1. currencies.json cache (<see cref="PathHelper.GetCurrenciesPath"/>, shared by the app and the extension),
///    refreshed from Frankfurter <c>GET /currencies</c> at most once every 7 days;
/// 2. built-in list of <see cref="CurrencyMapper"/> when there is no usable cache.
/// Kind and name come from the API; symbols come from CurrencyMapper.
/// <see cref="RefreshAsync"/> never throws: on failure (network, empty or corrupted list)
/// the current list is kept. After a failed download, no new attempt is made for
/// <see cref="RetryAfterFailure"/> (in memory, per instance).
/// </summary>
/// <remarks>
/// To let <see cref="Services.CurrencyService.IsValidCurrencyCode"/> accept the catalog codes, wire it at startup:
/// <c>CurrencyService.KnownCodesProvider = code => catalog.TryGet(code, out _);</c>
/// </remarks>
public sealed class CurrencyCatalog : ICurrencyCatalog
{
    /// <summary>Minimum age of the cache before a new download.</summary>
    internal static readonly TimeSpan RefreshInterval = TimeSpan.FromDays(7);

    /// <summary>Delay before retrying after a failed download.</summary>
    internal static readonly TimeSpan RetryAfterFailure = TimeSpan.FromHours(1);

    /// <summary>Clock tolerance: a cache dated further in the future is considered stale.</summary>
    internal static readonly TimeSpan FutureTolerance = TimeSpan.FromMinutes(5);

    private const string CurrenciesEndpoint = "currencies";

    private static readonly HttpClient _defaultHttpClient = new()
    {
        BaseAddress = new Uri("https://api.frankfurter.dev/v2/"),
        Timeout = TimeSpan.FromSeconds(8)
    };

    private readonly string _cacheFilePath;
    private readonly HttpClient _httpClient;
    private readonly TimeProvider _timeProvider;
    private readonly SemaphoreSlim _refreshLock = new(1, 1);

    // Frozen catalog (demo mode): built-in list, never reads the cache nor touches the network.
    private readonly bool _frozen;

    // Immutable snapshot, replaced by reference assignment.
    private volatile Snapshot _snapshot;
    private DateTimeOffset? _lastFailedAttemptUtc;

    public CurrencyCatalog() : this(PathHelper.GetCurrenciesPath())
    {
    }

    /// <summary>
    /// Explicit cache path and injectable dependencies (unit tests).
    /// Null parameters: shared HTTP client (Frankfurter v2), system clock.
    /// </summary>
    internal CurrencyCatalog(string cacheFilePath, HttpClient? httpClient = null, TimeProvider? timeProvider = null)
    {
        _cacheFilePath = cacheFilePath;
        _httpClient = httpClient ?? _defaultHttpClient;
        _timeProvider = timeProvider ?? TimeProvider.System;
        _snapshot = TryLoadCache() ?? Snapshot.BuiltIn();
    }

    private CurrencyCatalog(Snapshot snapshot)
    {
        _cacheFilePath = string.Empty;
        _httpClient = _defaultHttpClient;
        _timeProvider = TimeProvider.System;
        _snapshot = snapshot;
        _frozen = true;
    }

    /// <summary>
    /// Frozen catalog for the demo mode: the built-in list only (deterministic), currencies.json is never read
    /// nor written and <see cref="RefreshAsync"/> does nothing (no network).
    /// </summary>
    internal static CurrencyCatalog CreateFrozen() => new(Snapshot.BuiltIn());

    /// <summary>True for <see cref="CreateFrozen"/> (demo mode).</summary>
    internal bool IsFrozen => _frozen;

    /// <inheritdoc />
    public IReadOnlyList<CurrencyInfo> All => _snapshot.Currencies;

    /// <summary>True when the list comes from the API (cache or download), false for the built-in fallback.</summary>
    public bool IsFromApi => _snapshot.FetchedAtUtc.HasValue;

    /// <summary>Time of the API download behind the current list; null for the built-in fallback.</summary>
    public DateTimeOffset? LastFetchedUtc => _snapshot.FetchedAtUtc;

    /// <inheritdoc />
    public bool TryGet(string code, out CurrencyInfo info)
    {
        if (CurrencyCode.TryParse(code, out var parsed)
            && _snapshot.ByCode.TryGetValue(parsed.Value, out var found))
        {
            info = found;
            return true;
        }
        info = null!;
        return false;
    }

    /// <summary>
    /// Downloads the list from the API if the cache is older than 7 days (re-reading currencies.json
    /// first, in case the other process refreshed it). Keeps the current list on failure. Never throws.
    /// </summary>
    public async Task RefreshAsync(CancellationToken ct)
    {
        if (_frozen) return;

        try
        {
            await _refreshLock.WaitAsync(ct).ConfigureAwait(false);
            try
            {
                var fromDisk = TryLoadCache();
                if (fromDisk is not null && IsNewer(fromDisk, _snapshot)) _snapshot = fromDisk;

                var now = _timeProvider.GetUtcNow();
                if (IsFresh(_snapshot, now)) return;
                if (_lastFailedAttemptUtc is { } failedAt && now - failedAt < RetryAfterFailure && now >= failedAt) return;

                var downloaded = await DownloadAsync(now, ct).ConfigureAwait(false);
                if (downloaded is null)
                {
                    _lastFailedAttemptUtc = now;
                    return;
                }

                _lastFailedAttemptUtc = null;
                _snapshot = downloaded.Value.Snapshot;
                await SaveAsync(downloaded.Value.File).ConfigureAwait(false);
            }
            finally
            {
                _refreshLock.Release();
            }
        }
        catch (Exception ex)
        {
            System.Diagnostics.Debug.WriteLine($"CurrencyCatalog: refresh failed: {ex.Message}");
        }
    }

    private static bool IsNewer(Snapshot candidate, Snapshot current) =>
        current.FetchedAtUtc is not { } currentAt
        || (candidate.FetchedAtUtc is { } candidateAt && candidateAt > currentAt);

    private static bool IsFresh(Snapshot snapshot, DateTimeOffset now)
    {
        if (snapshot.FetchedAtUtc is not { } fetchedAt) return false;
        var age = now - fetchedAt;
        return age >= -FutureTolerance && age < RefreshInterval;
    }

    private async Task<(Snapshot Snapshot, CatalogCacheFile File)?> DownloadAsync(DateTimeOffset now, CancellationToken ct)
    {
        using var response = await _httpClient.GetAsync(CurrenciesEndpoint, ct).ConfigureAwait(false);
        if (!response.IsSuccessStatusCode)
        {
            System.Diagnostics.Debug.WriteLine($"CurrencyCatalog: HTTP {(int)response.StatusCode}");
            return null;
        }

        string json = await response.Content.ReadAsStringAsync(ct).ConfigureAwait(false);
        FrankfurterCurrencyDto[]? entries;
        try
        {
            entries = JsonSerializer.Deserialize(json, CatalogJsonContext.Default.FrankfurterCurrencyDtoArray);
        }
        catch (JsonException ex)
        {
            System.Diagnostics.Debug.WriteLine($"CurrencyCatalog: invalid API response: {ex.Message}");
            return null;
        }

        var currencies = CatalogBuilder.FromApi(entries);
        if (currencies.Count == 0) return null;

        var file = new CatalogCacheFile
        {
            FetchedAtUtc = now,
            Currencies = entries!.Where(e => e is not null).ToList()
        };
        return (new Snapshot(currencies, now), file);
    }

    private Snapshot? TryLoadCache()
    {
        if (!AtomicFile.TryReadAllText(_cacheFilePath, out var json)) return null;

        try
        {
            var file = JsonSerializer.Deserialize(json, CatalogJsonContext.Default.CatalogCacheFile);
            var currencies = CatalogBuilder.FromApi(file?.Currencies);
            if (file is null || currencies.Count == 0) return null;
            return new Snapshot(currencies, file.FetchedAtUtc);
        }
        catch (JsonException ex)
        {
            System.Diagnostics.Debug.WriteLine($"CurrencyCatalog: corrupted cache: {ex.Message}");
            return null;
        }
    }

    private async Task SaveAsync(CatalogCacheFile file)
    {
        try
        {
            string json = JsonSerializer.Serialize(file, CatalogJsonContext.Default.CatalogCacheFile);
            await AtomicFile.WriteAllTextAsync(_cacheFilePath, json).ConfigureAwait(false);
        }
        catch (Exception ex)
        {
            System.Diagnostics.Debug.WriteLine($"CurrencyCatalog: unable to save cache: {ex.Message}");
        }
    }

    /// <summary>Immutable list + index. <see cref="FetchedAtUtc"/> is null for the built-in list.</summary>
    private sealed class Snapshot
    {
        public IReadOnlyList<CurrencyInfo> Currencies { get; }
        public Dictionary<string, CurrencyInfo> ByCode { get; }
        public DateTimeOffset? FetchedAtUtc { get; }

        public Snapshot(IReadOnlyList<CurrencyInfo> currencies, DateTimeOffset? fetchedAtUtc)
        {
            Currencies = currencies;
            FetchedAtUtc = fetchedAtUtc;
            var byCode = new Dictionary<string, CurrencyInfo>(currencies.Count, StringComparer.Ordinal);
            foreach (var info in currencies) byCode.TryAdd(info.Code.Value, info);
            ByCode = byCode;
        }

        public static Snapshot BuiltIn() => new(CatalogBuilder.FromBuiltIn(), null);
    }
}
