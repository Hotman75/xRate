using System;
using System.Threading;
using System.Threading.Tasks;
using xRate.Core.Currencies;
using xRate.Core.History;
using xRate.Presentation.Palette.Details;

namespace xRateExt.DetailsPane;

/// <summary>
/// 30-day series of the pairs shown in the Details pane, kept in memory. <see cref="TryGet"/> answers from memory at once;
/// an unknown pair starts one background fetch (<see cref="IHistoryService.GetSeriesAsync"/>, local history cache first),
/// then <c>loaded</c> runs so the page redraws. A pair is fetched once: its result, even a failure, is remembered until
/// <see cref="Invalidate"/>, so a redraw never starts it again (no loop when offline). At most
/// <see cref="MaxConcurrentLoads"/> fetches run at once in the process (a list asks for every row), the others wait their
/// turn; least recently used pairs are forgotten beyond <see cref="MaxPairs"/>. Thread-safe; never throws.
/// </summary>
internal sealed class PairSeriesCache
{
    private const int MaxPairs = 64;
    private const int MaxConcurrentLoads = 2;

    // Shared by every page of the process: one list or several, the history loads stay bounded.
    private static readonly SemaphoreSlim Loads = new(MaxConcurrentLoads, MaxConcurrentLoads);

    private readonly Func<IHistoryService> _history;
    private readonly Action _loaded;
    private readonly object _gate = new();
    private readonly LruMap<(CurrencyCode, CurrencyCode), Entry> _entries = new(MaxPairs);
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
            _entries.Set((from, to), new Entry(null));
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
            return _entries.TryPeek((from, to), out Entry? entry) ? entry.Series : null;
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
        bool entered = false;
        try
        {
            await Loads.WaitAsync().ConfigureAwait(false);
            entered = true;
            // Still wanted? Evicted or invalidated while waiting: a later TryGet starts it again.
            if (!IsPending(from, to, generation)) return;
            series = await _history().GetSeriesAsync(from, to, HistoryRange.Month, CancellationToken.None).ConfigureAwait(false);
        }
#pragma warning disable CA1031 // Background fetch: a failure leaves the pane without the 7 / 30-day figures.
        catch (Exception ex)
#pragma warning restore CA1031
        {
            System.Diagnostics.Debug.WriteLine($"Details series of {from}/{to} failed: {ex.Message}");
        }
        finally
        {
            if (entered) Loads.Release();
        }

        lock (_gate)
        {
            // Invalidated, or evicted meanwhile (not kept: a later TryGet fetches it again).
            if (generation != _generation || !_entries.TryPeek((from, to), out _)) return;
            _entries.Set((from, to), new Entry(series));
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

    private bool IsPending(CurrencyCode from, CurrencyCode to, int generation)
    {
        lock (_gate)
        {
            return generation == _generation && _entries.TryPeek((from, to), out Entry? entry) && entry.Series is null;
        }
    }

    private sealed record Entry(RateSeries? Series);
}
