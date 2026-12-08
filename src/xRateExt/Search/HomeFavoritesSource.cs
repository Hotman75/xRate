using System;
using System.Collections.Concurrent;
using System.Collections.Generic;
using System.Threading;
using System.Threading.Tasks;
using xRate.Core.Currencies;
using xRate.Core.History;
using xRate.Core.Models;
using xRate.Presentation.Palette;
using xRateExt.Hosting;

namespace xRateExt.Search;

/// <summary>
/// Data of the home "Favorites" rows (<see cref="HomeFavoritesComposer"/>): the favorites last read (from memory, no
/// file read while drawing), their rates from the shared cache (a pair missing from it: the rate fetched live by
/// <see cref="FetchMissingAsync"/>, kept <see cref="ConversionResult.StaleAfter"/>; a pair the provider cannot price
/// is not fetched again before that delay) and their 7-day series (<see cref="WeekSeriesFetch"/>, redraw when loaded).
/// </summary>
internal sealed class HomeFavoritesSource
{
    private readonly PaletteHost _host;
    private readonly WeekSeriesFetch _week;

    // Live fetches of the pairs the shared cache does not hold ("EUR>BTC"): rate (null = no rate) and fetch time.
    private readonly ConcurrentDictionary<string, LiveRate> _live = new(StringComparer.Ordinal);

    /// <param name="host">Services, favorites and rates cache.</param>
    /// <param name="redraw">Redraws the home view when the 7-day series are loaded.</param>
    public HomeFavoritesSource(PaletteHost host, Action redraw)
    {
        _host = host;
        _week = new WeekSeriesFetch(host, redraw);
    }

    /// <summary>After a successful "Refresh rates": live rates and 7-day series are fetched again.</summary>
    public void Invalidate()
    {
        _live.Clear();
        _week.Invalidate();
    }

    /// <summary>
    /// Favorite pair rows of <paramref name="context"/> (empty without favorite pair: the home keeps the default pair
    /// row). <paramref name="needsFetch"/>: a rate is unknown or stale, the caller fetches in the background.
    /// </summary>
    public IReadOnlyList<PaletteRow> Build(PaletteContext context, out bool needsFetch)
    {
        needsFetch = false;
        CurrencyCode from = context.DefaultSource;
        IReadOnlyList<CurrencyCode> targets = TargetsOf(from);
        if (from.IsEmpty || targets.Count == 0) return [];

        DateTime now = DateTime.UtcNow;
        var rates = new Dictionary<CurrencyCode, double>(targets.Count);
        foreach (CurrencyCode to in targets)
        {
            ConversionResult? cached = _host.Rates.GetCachedConversion(from.Value, to.Value);
            if (RateOf(cached) is { } rate)
            {
                rates[to] = rate;
                if (cached!.IsStale) needsFetch = true;
                continue;
            }

            if (_live.TryGetValue(KeyOf(from, to), out LiveRate live))
            {
                if (live.Rate is { } liveRate) rates[to] = liveRate;
                if (!live.IsFresh(now)) needsFetch = true;
            }
            else
            {
                needsFetch = true;
            }
        }

        IReadOnlyDictionary<string, RateSeries>? series = _week.Get(from, targets);
        return HomeFavoritesComposer.Rows(
            context, targets, to => rates.TryGetValue(to, out double rate) ? rate : null, series, _host.Catalog);
    }

    /// <summary>
    /// Background part of the home fetch: refreshes the shared cache when stale, then fetches live the favorite pairs
    /// it still lacks (except those fetched less than <see cref="ConversionResult.StaleAfter"/> ago, priced or not).
    /// <see cref="OperationCanceledException"/> when <paramref name="ct"/> is cancelled.
    /// </summary>
    public async Task FetchMissingAsync(PaletteContext context, CancellationToken ct)
    {
        CurrencyCode from = context.DefaultSource;
        IReadOnlyList<CurrencyCode> targets = TargetsOf(from);
        if (from.IsEmpty || targets.Count == 0) return;

        // One refresh of the shared cache covers every pair (all rates of the provider at once).
        await _host.Rates.RefreshIfStaleAsync(ct).ConfigureAwait(false);

        foreach (CurrencyCode to in targets)
        {
            ct.ThrowIfCancellationRequested();
            if (RateOf(_host.Rates.GetCachedConversion(from.Value, to.Value)) is not null) continue;

            string key = KeyOf(from, to);
            if (_live.TryGetValue(key, out LiveRate known) && known.IsFresh(DateTime.UtcNow)) continue;

            double? rate = null;
            try
            {
                rate = RateOf(await _host.Rates.GetConversionAsync(from.Value, to.Value).WaitAsync(ct).ConfigureAwait(false));
            }
            catch (OperationCanceledException) when (ct.IsCancellationRequested)
            {
                throw;
            }
#pragma warning disable CA1031 // One pair failing must not stop the others; remembered as "no rate" (back-off).
            catch (Exception ex)
#pragma warning restore CA1031
            {
                System.Diagnostics.Debug.WriteLine($"Favorite rate fetch failed ({key}): {ex.Message}");
            }
            _live[key] = new LiveRate(rate, DateTime.UtcNow);
        }
    }

    /// <summary>Targets of the favorites last read (<see cref="PaletteHost.PeekFavorites"/>): no file read, no change event.</summary>
    private IReadOnlyList<CurrencyCode> TargetsOf(CurrencyCode from) =>
        _host.PeekFavorites() is { } favorites ? HomeFavoritesComposer.Targets(from, favorites.Favorites) : [];

    private static string KeyOf(CurrencyCode from, CurrencyCode to) => $"{from.Value}>{to.Value}";

    /// <summary>Usable rate of <paramref name="result"/> (finite, positive), or null.</summary>
    private static double? RateOf(ConversionResult? result) =>
        result?.Rates is { Length: > 0 } rates && double.IsFinite(rates[0].Rate) && rates[0].Rate > 0 ? rates[0].Rate : null;

    /// <summary>Live fetch of one pair: <see cref="Rate"/> null when the provider gave none.</summary>
    private readonly record struct LiveRate(double? Rate, DateTime FetchedAtUtc)
    {
        public bool IsFresh(DateTime nowUtc) => nowUtc - FetchedAtUtc < ConversionResult.StaleAfter;
    }
}
