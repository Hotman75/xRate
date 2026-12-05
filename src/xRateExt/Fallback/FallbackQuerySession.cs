using System;
using xRate.Presentation.Palette;
using xRate.Presentation.Palette.Markup;
using xRate.Presentation.Palette.Search;
using xRateExt.Hosting;
using xRateExt.Search;

namespace xRateExt.Fallback;

/// <summary>
/// One evaluation of the root search shared by the fallback items (first target and the extra slots 1 and 2): the query
/// is interpreted and computed once per keystroke, from the shared cache alone. Also owns the side work of the root
/// search: the cache-file re-read (at most every <see cref="CacheCheckIntervalMs"/>), the silent preload of an empty cache
/// (<see cref="PaletteCacheWarmup"/>, not in demo) and the background fetch of dated rates
/// (<see cref="FallbackDatedPrefetch"/>). When either brings new rates, <see cref="Updated"/> is raised so that every item
/// shows the current query again. Thread-safe; <see cref="Evaluate"/> never throws.
/// Lock order: a caller may hold its own lock when calling <see cref="Evaluate"/>; <see cref="Updated"/> is raised
/// outside this session's lock.
/// </summary>
internal sealed class FallbackQuerySession
{
    private static readonly PaletteFavoritesState NoFavorites = new(false, default, [], 0);
    private const long CacheCheckIntervalMs = 2000;

    /// <summary>Lifetime of a cached evaluation: the items of one keystroke share it, a later keystroke recomputes.</summary>
    private const long EvaluationLifetimeMs = 2000;

    private readonly PaletteHost _host;
    private readonly object _gate = new();
    private long? _lastCacheCheck; // Environment.TickCount64 of the last cache-file check (null: never); guarded by _gate
    private FallbackDatedPrefetch? _prefetch; // created on the first dated query; guarded by _gate
    private PaletteCacheWarmup? _warmup; // created on the first conversion query (not in demo); guarded by _gate
    private string? _cachedQuery; // guarded by _gate
    private FallbackEvaluation? _cached; // guarded by _gate
    private long _cachedAt; // guarded by _gate

    public FallbackQuerySession(PaletteHost host)
    {
        _host = host;
    }

    /// <summary>
    /// New rates are in memory (empty cache preloaded, or dated rates fetched): the query given (null: whatever the
    /// current one is) may now convert. Raised on a background thread.
    /// </summary>
    public event Action<string?>? Updated;

    /// <summary>
    /// Conversion of <paramref name="query"/> from the cache (null when it is not a conversion naming a currency, or its
    /// dated rates are not in memory yet). The same query within <see cref="EvaluationLifetimeMs"/> reuses the evaluation.
    /// </summary>
    public FallbackEvaluation? Evaluate(string? query)
    {
        string key = query ?? string.Empty;
        try
        {
            lock (_gate)
            {
                long now = Environment.TickCount64;
                if (_cachedQuery is not null && string.Equals(_cachedQuery, key, StringComparison.Ordinal) && now - _cachedAt < EvaluationLifetimeMs)
                {
                    return _cached;
                }

                bool prefetchScheduled = false;
                FallbackEvaluation? evaluation = Compute(key, ref prefetchScheduled);
                if (!prefetchScheduled) _prefetch?.Cancel();

                _cachedQuery = key;
                _cached = evaluation;
                _cachedAt = now;
                return evaluation;
            }
        }
#pragma warning disable CA1031 // Never let an exception reach the Command Palette host: the items hide.
        catch (Exception ex)
#pragma warning restore CA1031
        {
            System.Diagnostics.Debug.WriteLine($"Fallback evaluation failed: {ex.Message}");
            Forget();
            return null;
        }
    }

    private FallbackEvaluation? Compute(string query, ref bool prefetchScheduled)
    {
        // Most root searches are app or file names: rejected before any disk access.
        if (!PaletteFallbackGate.MayBeConversion(query)) return null;

        PaletteContext context = _host.CreateContext();
        PaletteIntent intent = PaletteInterpreter.Interpret(query, context, _host.Today);
        // "112 eur = 120 usd": bank markup, as on the xRate page (same reader, same row).
        intent = BankMarkupReader.Apply(intent, query, context, _host.Today);
        if (intent.Kind != PaletteIntentKind.Convert || !PaletteInterpreter.HasExplicitCurrency(intent)) return null;

        // The app or the extension page may have refreshed rates_all.json since: re-read it (cache only, no network),
        // at most every CacheCheckIntervalMs to keep typing cheap.
        long now = Environment.TickCount64;
        if (_lastCacheCheck is not { } last || now - last >= CacheCheckIntervalMs)
        {
            _lastCacheCheck = now;
            _host.Rates.ReloadCacheIfFileChanged();

            // Empty cache (just installed, never synced): one silent preload in the background, then OnCacheWarmed.
            if (!_host.Services.IsDemo)
            {
                _warmup ??= new PaletteCacheWarmup(
                    () => _host.Rates.LastSyncUtc is null, ct => _host.Rates.RefreshIfStaleAsync(ct), OnCacheWarmed);
                _warmup.TryStart();
            }
        }

        // Dated query: rates already in memory only (fetched by the page), never today's rate; otherwise hidden.
        PaletteRateSet rates = _host.Acquirer.FromCache(intent, context);
        if (rates.AsOf is not null && !rates.IsComplete)
        {
            // Fetched once typing pauses, then shown again through OnDatedRatesLoaded.
            _prefetch ??= new FallbackDatedPrefetch(_host.Acquirer, OnDatedRatesLoaded);
            _prefetch.Schedule(query, intent, context);
            prefetchScheduled = true;
            return null;
        }

        AdjustedResult result = intent.BankMarkup is not null
            ? AdjustedResult.ComputeBankMarkup(intent, context, rates)
            : AdjustedResult.Compute(intent, context, rates, _host.ReadAdjustment(), NoFavorites);
        return new FallbackEvaluation(result, rates, context);
    }

    /// <summary>Dated rates of <paramref name="query"/> now in memory.</summary>
    private void OnDatedRatesLoaded(string query)
    {
        Forget();
        Raise(query);
    }

    /// <summary>The empty cache was preloaded: re-read rates_all.json on the next evaluation.</summary>
    private void OnCacheWarmed()
    {
        lock (_gate)
        {
            _lastCacheCheck = null;
        }
        Forget();
        Raise(null);
    }

    private void Forget()
    {
        lock (_gate)
        {
            _cachedQuery = null;
            _cached = null;
        }
    }

    private void Raise(string? query)
    {
        Action<string?>? handlers = Updated;
        if (handlers is null) return;
        foreach (Delegate handler in handlers.GetInvocationList())
        {
            try
            {
                ((Action<string?>)handler)(query);
            }
#pragma warning disable CA1031 // Background callback: one item failing does not stop the others.
            catch (Exception ex)
#pragma warning restore CA1031
            {
                System.Diagnostics.Debug.WriteLine($"Fallback update failed: {ex.Message}");
            }
        }
    }
}
