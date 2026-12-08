namespace xRate.Presentation.Palette.Details;

/// <summary>
/// Map keeping the <see cref="Capacity"/> most recently used entries (Details pane caches of the palette: 30-day series
/// and hero images per pair). <see cref="TryGetValue"/> and <see cref="Set"/> mark an entry as most recently used;
/// <see cref="Set"/> evicts the least recently used one beyond the capacity. Not thread-safe: the caller holds its lock.
/// </summary>
public sealed class LruMap<TKey, TValue>
    where TKey : notnull
{
    private readonly Dictionary<TKey, LinkedListNode<KeyValuePair<TKey, TValue>>> _map;
    private readonly LinkedList<KeyValuePair<TKey, TValue>> _order = new();

    /// <param name="capacity">Maximum number of entries (at least 1).</param>
    public LruMap(int capacity)
    {
        ArgumentOutOfRangeException.ThrowIfLessThan(capacity, 1);
        Capacity = capacity;
        _map = new Dictionary<TKey, LinkedListNode<KeyValuePair<TKey, TValue>>>(capacity);
    }

    public int Capacity { get; }

    public int Count => _map.Count;

    /// <summary>Value of <paramref name="key"/>, marked as most recently used.</summary>
    public bool TryGetValue(TKey key, out TValue value)
    {
        if (_map.TryGetValue(key, out var node))
        {
            Promote(node);
            value = node.Value.Value;
            return true;
        }
        value = default!;
        return false;
    }

    /// <summary>Value of <paramref name="key"/> without changing the order (a read that is not a use).</summary>
    public bool TryPeek(TKey key, out TValue value)
    {
        if (_map.TryGetValue(key, out var node))
        {
            value = node.Value.Value;
            return true;
        }
        value = default!;
        return false;
    }

    /// <summary>Adds or replaces <paramref name="key"/> as most recently used; evicts the least recently used beyond the capacity.</summary>
    public void Set(TKey key, TValue value)
    {
        if (_map.TryGetValue(key, out var node))
        {
            node.Value = new KeyValuePair<TKey, TValue>(key, value);
            Promote(node);
            return;
        }

        _map[key] = _order.AddFirst(new KeyValuePair<TKey, TValue>(key, value));
        while (_map.Count > Capacity && _order.Last is { } last)
        {
            _order.RemoveLast();
            _map.Remove(last.Value.Key);
        }
    }

    /// <summary>Removes <paramref name="key"/>; false when absent.</summary>
    public bool Remove(TKey key)
    {
        if (!_map.Remove(key, out var node)) return false;
        _order.Remove(node);
        return true;
    }

    /// <summary>Removes every entry.</summary>
    public void Clear()
    {
        _map.Clear();
        _order.Clear();
    }

    private void Promote(LinkedListNode<KeyValuePair<TKey, TValue>> node)
    {
        if (ReferenceEquals(_order.First, node)) return;
        _order.Remove(node);
        _order.AddFirst(node);
    }
}
