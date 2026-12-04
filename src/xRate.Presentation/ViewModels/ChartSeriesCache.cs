using System.Diagnostics.CodeAnalysis;
using xRate.Core.History;

namespace xRate.Presentation.ViewModels;

/// <summary>
/// Session memory cache of the chart series (phase 11 T22), per <see cref="ChartLoadKey"/> (pair + preset range or free
/// window): coming back to a pair or a range already seen shows its curve at once instead of the empty state. Shared by
/// the single chart and the Compare chart (same series for the same key). Never returns the curve of another pair: an
/// entry whose series does not match its key is refused. Least recently used entries are dropped beyond
/// <see cref="Capacity"/>; cleared when the rates are refreshed (<see cref="Clear"/>). UI thread only.
/// </summary>
internal sealed class ChartSeriesCache
{
    /// <summary>Default number of series kept.</summary>
    public const int DefaultCapacity = 32;

    private readonly Dictionary<ChartLoadKey, LinkedListNode<KeyValuePair<ChartLoadKey, RateSeries>>> _entries = [];
    private readonly LinkedList<KeyValuePair<ChartLoadKey, RateSeries>> _recent = new();

    public ChartSeriesCache(int capacity = DefaultCapacity)
    {
        ArgumentOutOfRangeException.ThrowIfLessThan(capacity, 1);
        Capacity = capacity;
    }

    /// <summary>Maximum number of series kept.</summary>
    public int Capacity { get; }

    /// <summary>Number of series kept.</summary>
    public int Count => _entries.Count;

    /// <summary>Series of <paramref name="key"/> when kept (and marks it as recently used).</summary>
    public bool TryGet(ChartLoadKey key, [NotNullWhen(true)] out RateSeries? series)
    {
        ArgumentNullException.ThrowIfNull(key);
        if (_entries.TryGetValue(key, out var node))
        {
            _recent.Remove(node);
            _recent.AddFirst(node);
            series = node.Value.Value;
            return true;
        }
        series = null;
        return false;
    }

    /// <summary>
    /// Keeps <paramref name="series"/> for <paramref name="key"/> (stale series included: the cache is cleared at the next
    /// rates refresh). Ignored when the series is not the pair of the key. False when ignored.
    /// </summary>
    public bool Set(ChartLoadKey key, RateSeries series)
    {
        ArgumentNullException.ThrowIfNull(key);
        ArgumentNullException.ThrowIfNull(series);
        if (series.Base != key.Base || series.Quote != key.Quote) return false;

        if (_entries.TryGetValue(key, out var existing))
        {
            _recent.Remove(existing);
            _entries.Remove(key);
        }

        var node = _recent.AddFirst(new KeyValuePair<ChartLoadKey, RateSeries>(key, series));
        _entries[key] = node;
        while (_entries.Count > Capacity && _recent.Last is { } oldest)
        {
            _recent.RemoveLast();
            _entries.Remove(oldest.Value.Key);
        }
        return true;
    }

    /// <summary>Forgets every series (rates refreshed).</summary>
    public void Clear()
    {
        _entries.Clear();
        _recent.Clear();
    }
}
