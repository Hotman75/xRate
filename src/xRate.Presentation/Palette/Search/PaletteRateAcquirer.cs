using xRate.Core.Currencies;
using xRate.Core.History;
using xRate.Core.Models;
using xRate.Core.Services;

namespace xRate.Presentation.Palette.Search;

/// <summary>
/// Gets the rates a palette query needs.
/// One source currency: v1 path (<see cref="IRatesService.GetConversionAsync"/>, network then cache).
/// Mixed currencies: shared cache after a refresh if stale; a pair missing from the cache (e.g. a crypto) goes
/// through <see cref="IRatesService.GetConversionAsync"/>. Offline, both paths fall back to the cache (v1 N12).
/// Dated query: rates of <see cref="IHistoricalRates"/> only, never the current ones.
/// </summary>
public sealed class PaletteRateAcquirer
{
    private readonly IRatesService _rates;
    private readonly Func<CancellationToken, Task<SyncStatus>> _refreshIfStale;
    private readonly Func<DateTime> _utcNow;
    private readonly IHistoricalRates? _dated;

    /// <param name="rates">Rates service (shared <c>CurrencyService</c> in the extension).</param>
    /// <param name="refreshIfStale">Refresh of the shared cache when stale (<c>CurrencyService.RefreshIfStaleAsync</c>).</param>
    /// <param name="utcNow">Clock of the freshness check; null = <see cref="DateTime.UtcNow"/>.</param>
    public PaletteRateAcquirer(
        IRatesService rates, Func<CancellationToken, Task<SyncStatus>> refreshIfStale, Func<DateTime>? utcNow = null)
        : this(rates, refreshIfStale, utcNow, null)
    {
    }

    /// <param name="rates">Rates service (shared <c>CurrencyService</c> in the extension).</param>
    /// <param name="refreshIfStale">Refresh of the shared cache when stale (<c>CurrencyService.RefreshIfStaleAsync</c>).</param>
    /// <param name="utcNow">Clock of the freshness check; null = <see cref="DateTime.UtcNow"/>.</param>
    /// <param name="dated">
    /// Rates of a past date for queries with <see cref="Core.Parsing.ConversionQuery.AsOf"/>; null = such a
    /// query has no rate ("No rate for ... on ..."), never today's rate.
    /// </param>
    public PaletteRateAcquirer(
        IRatesService rates, Func<CancellationToken, Task<SyncStatus>> refreshIfStale, Func<DateTime>? utcNow, IHistoricalRates? dated)
    {
        ArgumentNullException.ThrowIfNull(rates);
        ArgumentNullException.ThrowIfNull(refreshIfStale);
        _rates = rates;
        _refreshIfStale = refreshIfStale;
        _utcNow = utcNow ?? (() => DateTime.UtcNow);
        _dated = dated;
    }

    /// <summary>Requested date of a convert intent (null = current rates).</summary>
    public static DateOnly? AsOfOf(PaletteIntent intent)
    {
        ArgumentNullException.ThrowIfNull(intent);
        return intent.Kind == PaletteIntentKind.Convert ? intent.Query?.AsOf : null;
    }

    /// <summary>
    /// Distinct pairs (term currency → target, defaults applied) of a convert intent, in term order, for every target
    /// ("100 usd to eur, gbp": USD → EUR then USD → GBP) and the other reading of an ambiguous number
    /// (<see cref="PaletteReadings.All"/>).
    /// </summary>
    public static IReadOnlyList<PaletteRatePair> PairsOf(PaletteIntent intent, PaletteContext context)
    {
        ArgumentNullException.ThrowIfNull(intent);
        ArgumentNullException.ThrowIfNull(context);
        if (intent.Kind != PaletteIntentKind.Convert || intent.Query is not { Terms.Count: > 0 }) return [];

        var pairs = new List<PaletteRatePair>();
        foreach (PaletteIntent reading in PaletteReadings.All(intent))
        {
            if (reading.Query is not { Terms.Count: > 0 } query) continue;
            CurrencyCode target = PaletteDefaults.TargetOf(query, context);
            if (target.IsEmpty) continue;

            foreach (var term in query.Terms)
            {
                CurrencyCode source = PaletteDefaults.SourceOf(term, context);
                if (source.IsEmpty) continue;
                var pair = new PaletteRatePair(source, target);
                if (!pairs.Contains(pair)) pairs.Add(pair);
            }
        }
        return pairs;
    }

    /// <summary>
    /// Rates from the shared cache when every pair is there and fresh (v1: no debounce, no network); null otherwise.
    /// </summary>
    public PaletteRateSet? TryFresh(PaletteIntent intent, PaletteContext context)
    {
        var pairs = PairsOf(intent, context);
        if (pairs.Count == 0) return null;
        if (AsOfOf(intent) is { } asOf) return DatedFromCache(pairs, asOf, requireAll: true);

        DateTime now = _utcNow();
        var results = new Dictionary<PaletteRatePair, ConversionResult>(pairs.Count);
        foreach (var pair in pairs)
        {
            var cached = _rates.GetCachedConversion(pair.From.Value, pair.To.Value);
            if (PaletteRateSet.RateOf(cached) is null || cached!.IsStaleAt(now)) return null;
            results[pair] = cached;
        }
        return new PaletteRateSet(pairs, results);
    }

    /// <summary>
    /// Current rates from the shared cache when every pair is there, stale or not (shown at once while a refresh
    /// runs); null when a pair is missing, for a dated query or when there is no pair. No network.
    /// </summary>
    public PaletteRateSet? TryCached(PaletteIntent intent, PaletteContext context)
    {
        var pairs = PairsOf(intent, context);
        if (pairs.Count == 0 || AsOfOf(intent) is not null) return null;

        var results = new Dictionary<PaletteRatePair, ConversionResult>(pairs.Count);
        foreach (var pair in pairs)
        {
            var cached = _rates.GetCachedConversion(pair.From.Value, pair.To.Value);
            if (PaletteRateSet.RateOf(cached) is null) return null;
            results[pair] = cached!;
        }
        return new PaletteRateSet(pairs, results);
    }

    /// <summary>Rates from the shared cache only, stale or not (result outside the page); no network.</summary>
    public PaletteRateSet FromCache(PaletteIntent intent, PaletteContext context)
    {
        var pairs = PairsOf(intent, context);
        if (AsOfOf(intent) is { } asOf) return DatedFromCache(pairs, asOf, requireAll: false)!;
        var results = new Dictionary<PaletteRatePair, ConversionResult>(pairs.Count);
        foreach (var pair in pairs)
        {
            var cached = _rates.GetCachedConversion(pair.From.Value, pair.To.Value);
            if (PaletteRateSet.RateOf(cached) is not null) results[pair] = cached!;
        }
        return new PaletteRateSet(pairs, results);
    }

    /// <summary>
    /// Rates of <paramref name="intent"/>, network allowed (see the class remarks). A pair whose rate stays unknown
    /// is absent from the result (the calculator then reports a missing rate).
    /// <paramref name="ct"/> stops the wait (new search); <see cref="OperationCanceledException"/> is then thrown.
    /// </summary>
    public async Task<PaletteRateSet> AcquireAsync(PaletteIntent intent, PaletteContext context, CancellationToken ct)
    {
        var pairs = PairsOf(intent, context);
        if (pairs.Count == 0) return PaletteRateSet.Empty;
        if (AsOfOf(intent) is { } asOf) return await AcquireDatedAsync(pairs, asOf, ct).ConfigureAwait(false);

        var results = new Dictionary<PaletteRatePair, ConversionResult>(pairs.Count);

        if (PaletteDefaults.TryGetSinglePair(intent, context, out var from, out var to))
        {
            var single = await _rates.GetConversionAsync(from.Value, to.Value).WaitAsync(ct).ConfigureAwait(false);
            if (PaletteRateSet.RateOf(single) is not null) results[new PaletteRatePair(from, to)] = single!;
            return new PaletteRateSet(pairs, results);
        }

        try
        {
            await _refreshIfStale(ct).ConfigureAwait(false);
        }
        catch (OperationCanceledException) when (ct.IsCancellationRequested)
        {
            throw;
        }
#pragma warning disable CA1031 // A failed refresh leaves the cache as it is: the cache and per-pair calls follow.
        catch (Exception ex)
#pragma warning restore CA1031
        {
            System.Diagnostics.Debug.WriteLine($"Rates refresh failed: {ex.Message}");
        }

        foreach (var pair in pairs)
        {
            ct.ThrowIfCancellationRequested();
            var cached = _rates.GetCachedConversion(pair.From.Value, pair.To.Value);
            if (PaletteRateSet.RateOf(cached) is not null)
            {
                results[pair] = cached!;
                continue;
            }

            var live = await _rates.GetConversionAsync(pair.From.Value, pair.To.Value).WaitAsync(ct).ConfigureAwait(false);
            if (PaletteRateSet.RateOf(live) is not null) results[pair] = live!;
        }
        return new PaletteRateSet(pairs, results);
    }

    /// <summary>
    /// Redraw after a sync change (v1 rule): each pair takes the cached result when it is at least as recent as the
    /// one shown (or when none was shown); no network. A dated set is returned as is.
    /// </summary>
    public PaletteRateSet RefreshFromCache(PaletteRateSet shown)
    {
        ArgumentNullException.ThrowIfNull(shown);
        if (shown.AsOf is not null) return shown; // a dated rate is never replaced by a current one
        var results = new Dictionary<PaletteRatePair, ConversionResult>(shown.Pairs.Count);
        foreach (var pair in shown.Pairs)
        {
            shown.Results.TryGetValue(pair, out var current);
            var cached = _rates.GetCachedConversion(pair.From.Value, pair.To.Value);
            bool cacheIsNewer = PaletteRateSet.RateOf(cached) is not null
                && (current is null
                    || (cached!.FetchedAtUtc is { } cachedAt && (current.FetchedAtUtc is not { } shownAt || cachedAt >= shownAt)));

            var chosen = cacheIsNewer ? cached : current;
            if (chosen is not null) results[pair] = chosen;
        }
        return new PaletteRateSet(shown.Pairs, results);
    }

    /// <summary>
    /// Dated rates of explicit <paramref name="pairs"/> (favorites page, fallback prefetch) from memory only,
    /// no network; with <paramref name="requireAll"/>, null unless every non-identity pair is known.
    /// </summary>
    public PaletteRateSet? DatedPairsFromCache(IReadOnlyList<PaletteRatePair> pairs, DateOnly asOf, bool requireAll)
    {
        ArgumentNullException.ThrowIfNull(pairs);
        return DatedFromCache(pairs, asOf, requireAll);
    }

    /// <summary>
    /// Dated rates of explicit <paramref name="pairs"/>, network allowed (one request per non-identity pair,
    /// in parallel); never today's rate. A pair whose rate stays unknown is absent from the result.
    /// </summary>
    public Task<PaletteRateSet> AcquireDatedPairsAsync(IReadOnlyList<PaletteRatePair> pairs, DateOnly asOf, CancellationToken ct)
    {
        ArgumentNullException.ThrowIfNull(pairs);
        return AcquireDatedAsync(pairs, asOf, ct);
    }

    /// <summary>
    /// Dated rates from the memory of <see cref="IHistoricalRates.TryGetCached"/> only (no network). With
    /// <paramref name="requireAll"/>: null unless every non-identity pair is known.
    /// </summary>
    private PaletteRateSet? DatedFromCache(IReadOnlyList<PaletteRatePair> pairs, DateOnly asOf, bool requireAll)
    {
        var dated = new Dictionary<PaletteRatePair, HistoricalRate>(pairs.Count);
        foreach (var pair in pairs)
        {
            if (pair.From == pair.To) continue;
            HistoricalRate? cached = SafeTryGetCached(pair, asOf);
            if (PaletteRateSet.RateOf(cached) is not null) dated[pair] = cached!;
            else if (requireAll) return null;
        }
        return new PaletteRateSet(pairs, asOf, dated);
    }

    /// <summary>Dated rates, network allowed (one request per non-identity pair, in parallel); never today's rate.</summary>
    private async Task<PaletteRateSet> AcquireDatedAsync(IReadOnlyList<PaletteRatePair> pairs, DateOnly asOf, CancellationToken ct)
    {
        var dated = new Dictionary<PaletteRatePair, HistoricalRate>(pairs.Count);
        if (_dated is null) return new PaletteRateSet(pairs, asOf, dated);

        var loads = pairs
            .Where(p => p.From != p.To)
            .Select(p => (Pair: p, Task: StartDated(p, asOf, ct)))
            .ToList();
        try
        {
            await Task.WhenAll(loads.Select(l => l.Task)).WaitAsync(ct).ConfigureAwait(false);
        }
        catch (OperationCanceledException) when (ct.IsCancellationRequested)
        {
            throw;
        }
#pragma warning disable CA1031 // A failed load counts as a missing rate (dated error), never as a palette failure.
        catch (Exception ex)
#pragma warning restore CA1031
        {
            System.Diagnostics.Debug.WriteLine($"Dated rates load failed: {ex.Message}");
        }
        foreach (var (pair, task) in loads)
        {
            HistoricalRate? rate = task.IsCompletedSuccessfully ? task.Result : null;
            if (PaletteRateSet.RateOf(rate) is not null) dated[pair] = rate!;
        }
        return new PaletteRateSet(pairs, asOf, dated);
    }

    /// <summary>Load of one dated pair; a synchronous failure becomes a faulted task (a missing rate).</summary>
    private Task<HistoricalRate?> StartDated(PaletteRatePair pair, DateOnly asOf, CancellationToken ct)
    {
        try
        {
            return _dated!.GetRateAsync(pair.From, pair.To, asOf, ct);
        }
#pragma warning disable CA1031 // Same rule as the asynchronous failures above.
        catch (Exception ex)
#pragma warning restore CA1031
        {
            return Task.FromException<HistoricalRate?>(ex);
        }
    }

    private HistoricalRate? SafeTryGetCached(PaletteRatePair pair, DateOnly asOf)
    {
        if (_dated is null) return null;
        try
        {
            return _dated.TryGetCached(pair.From, pair.To, asOf);
        }
#pragma warning disable CA1031 // A failing memory cache only means "not in memory".
        catch (Exception ex)
#pragma warning restore CA1031
        {
            System.Diagnostics.Debug.WriteLine($"Dated rate cache unavailable: {ex.Message}");
            return null;
        }
    }
}
