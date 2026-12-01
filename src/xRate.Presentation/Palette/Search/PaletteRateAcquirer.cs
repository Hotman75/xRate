using xRate.Core.Currencies;
using xRate.Core.Models;
using xRate.Core.Services;

namespace xRate.Presentation.Palette.Search;

/// <summary>
/// Gets the rates a palette query needs (§2 of docs/v2/PHASE7.md).
/// One source currency: v1 path (<see cref="IRatesService.GetConversionAsync"/>, network then cache).
/// Mixed currencies: shared cache after a refresh if stale; a pair missing from the cache (e.g. a crypto) goes
/// through <see cref="IRatesService.GetConversionAsync"/>. Offline, both paths fall back to the cache (v1 N12).
/// </summary>
public sealed class PaletteRateAcquirer
{
    private readonly IRatesService _rates;
    private readonly Func<CancellationToken, Task<SyncStatus>> _refreshIfStale;
    private readonly Func<DateTime> _utcNow;

    /// <param name="rates">Rates service (shared <c>CurrencyService</c> in the extension).</param>
    /// <param name="refreshIfStale">Refresh of the shared cache when stale (<c>CurrencyService.RefreshIfStaleAsync</c>).</param>
    /// <param name="utcNow">Clock of the freshness check; null = <see cref="DateTime.UtcNow"/>.</param>
    public PaletteRateAcquirer(
        IRatesService rates, Func<CancellationToken, Task<SyncStatus>> refreshIfStale, Func<DateTime>? utcNow = null)
    {
        ArgumentNullException.ThrowIfNull(rates);
        ArgumentNullException.ThrowIfNull(refreshIfStale);
        _rates = rates;
        _refreshIfStale = refreshIfStale;
        _utcNow = utcNow ?? (() => DateTime.UtcNow);
    }

    /// <summary>Distinct pairs (term currency → target, defaults applied) of a convert intent, in term order.</summary>
    public static IReadOnlyList<PaletteRatePair> PairsOf(PaletteIntent intent, PaletteContext context)
    {
        ArgumentNullException.ThrowIfNull(intent);
        ArgumentNullException.ThrowIfNull(context);
        if (intent.Kind != PaletteIntentKind.Convert || intent.Query is not { Terms.Count: > 0 } query) return [];

        CurrencyCode target = PaletteDefaults.TargetOf(query, context);
        if (target.IsEmpty) return [];

        var pairs = new List<PaletteRatePair>(query.Terms.Count);
        foreach (var term in query.Terms)
        {
            CurrencyCode source = PaletteDefaults.SourceOf(term, context);
            if (source.IsEmpty) continue;
            var pair = new PaletteRatePair(source, target);
            if (!pairs.Contains(pair)) pairs.Add(pair);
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

    /// <summary>Rates from the shared cache only, stale or not (result outside the page); no network.</summary>
    public PaletteRateSet FromCache(PaletteIntent intent, PaletteContext context)
    {
        var pairs = PairsOf(intent, context);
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
    /// one shown (or when none was shown); no network.
    /// </summary>
    public PaletteRateSet RefreshFromCache(PaletteRateSet shown)
    {
        ArgumentNullException.ThrowIfNull(shown);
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
}
