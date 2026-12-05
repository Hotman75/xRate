using System;
using System.Collections.Generic;
using System.Threading;
using System.Threading.Tasks;
using xRate.Core.Currencies;
using xRate.Core.History;

namespace xRateExt.DetailsPane;

/// <summary>
/// 30-day series of the pairs shown in the Details pane, kept in memory. <see cref="TryGet"/> answers from memory at once;
/// an unknown pair starts one background fetch (<see cref="IHistoryService.GetSeriesAsync"/>, local history cache first),
/// then <c>loaded</c> runs so the page redraws. A pair is fetched once: its result, even a failure, is remembered until
/// <see cref="Invalidate"/>, so a redraw never starts it again (no loop when offline). Bounded; thread-safe; never throws.
/// </summary>
internal sealed class PairSeriesCache
{
    private const int MaxPairs = 64;

    private readonly Func<IHistoryService> _history;
    private readonly Action _loaded;
    private readonly object _gate = new();
    private readonly Dictionary<(CurrencyCode, CurrencyCode), Entry> _entries = [];
    private int _generation;

    /// <param name="history">History service, resolved on the first fetch (Core services are lazy).</param>
    /// <param name="loaded">Runs once a fetch ends (redraw of the page); may run on any thread.</param>
    public PairSeriesCache(Func<IHistoryService> history, Action loaded)
    {
        _history = history;
        _loaded = loaded;
    }

    /// <summary>Series of <paramref name="from"/> → <paramref name="to"/> when known; otherwise starts its fetch (once) and returns null.</summary>
    public RateSeries? TryGet(CurrencyCode from, CurrencyCode to)
    {
        if (from.IsEmpty || to.IsEmpty || from == to) return null;

        int generation;
        lock (_gate)
        {
            if (_entries.TryGetValue((from, to), out Entry? entry)) return entry.Series;
            if (_entries.Count >= MaxPairs) _entries.Clear();
            _entries[(from, to)] = new Entry(null);
            generation = _generation;
        }

        _ = FetchAsync(from, to, generation);
        return null;
    }

    /// <summary>Series of <paramref name="from"/> → <paramref name="to"/> when already loaded; never starts a fetch.</summary>
    public RateSeries? Peek(CurrencyCode from, CurrencyCode to)
    {
        lock (_gate)
        {
            return _entries.TryGetValue((from, to), out Entry? entry) ? entry.Series : null;
        }
    }

    /// <summary>Forgets every series (after a successful "Refresh rates"): they are fetched again when next shown.</summary>
    public void Invalidate()
    {
        lock (_gate)
        {
            _entries.Clear();
            _generation++;
        }
    }

    private async Task FetchAsync(CurrencyCode from, CurrencyCode to, int generation)
    {
        RateSeries? series = null;
        try
        {
            series = await _history().GetSeriesAsync(from, to, HistoryRange.Month, CancellationToken.None).ConfigureAwait(false);
        }
#pragma warning disable CA1031 // Background fetch: a failure leaves the pane without the 7 / 30-day figures.
        catch (Exception ex)
#pragma warning restore CA1031
        {
            System.Diagnostics.Debug.WriteLine($"Details series of {from}/{to} failed: {ex.Message}");
        }

        lock (_gate)
        {
            if (generation != _generation) return;
            _entries[(from, to)] = new Entry(series);
        }

        if (series is null) return;
        try
        {
            _loaded();
        }
#pragma warning disable CA1031 // Background callback.
        catch (Exception ex)
#pragma warning restore CA1031
        {
            System.Diagnostics.Debug.WriteLine($"Details redraw failed: {ex.Message}");
        }
    }

    private sealed record Entry(RateSeries? Series);
}
