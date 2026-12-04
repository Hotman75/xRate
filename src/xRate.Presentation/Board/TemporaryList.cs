using xRate.Core.Currencies;

namespace xRate.Presentation.Board;

/// <summary>
/// Temporary currencies of the board (docs/v2/RETOURS-TESTS.md §1.3, D2): the most recent first, at most
/// <see cref="MaxTemporaries"/>, no duplicate. Session only: never written to the preferences.
/// </summary>
internal sealed class TemporaryList
{
    /// <summary>Maximum number of temporary currencies shown at once.</summary>
    public const int MaxTemporaries = 5;

    private readonly List<CurrencyInfo> _items = new(MaxTemporaries);

    /// <summary>Temporary currencies, the most recent first.</summary>
    public IReadOnlyList<CurrencyInfo> Items => _items;

    public int Count => _items.Count;

    /// <summary>True when no other temporary currency can be added.</summary>
    public bool IsFull => _items.Count >= MaxTemporaries;

    /// <summary>Index of <paramref name="code"/>; -1 when absent.</summary>
    public int IndexOf(CurrencyCode code)
    {
        for (int i = 0; i < _items.Count; i++)
        {
            if (_items[i].Code == code) return i;
        }
        return -1;
    }

    public bool Contains(CurrencyCode code) => IndexOf(code) >= 0;

    /// <summary>Adds <paramref name="currency"/> at the head. False when it is already present or the list is full.</summary>
    public bool AddFirst(CurrencyInfo currency)
    {
        ArgumentNullException.ThrowIfNull(currency);
        if (IsFull || Contains(currency.Code)) return false;
        _items.Insert(0, currency);
        return true;
    }

    /// <summary>Removes <paramref name="code"/>. False when absent.</summary>
    public bool Remove(CurrencyCode code)
    {
        int index = IndexOf(code);
        if (index < 0) return false;
        _items.RemoveAt(index);
        return true;
    }

    /// <summary>Replaces the currency at <paramref name="index"/> (same place in the list, D9).</summary>
    public void ReplaceAt(int index, CurrencyInfo currency)
    {
        ArgumentNullException.ThrowIfNull(currency);
        _items[index] = currency;
    }

    /// <summary>Removes every currency matching <paramref name="predicate"/>; returns the removed codes.</summary>
    public List<CurrencyCode> RemoveWhere(Func<CurrencyCode, bool> predicate)
    {
        ArgumentNullException.ThrowIfNull(predicate);
        var removed = new List<CurrencyCode>();
        for (int i = _items.Count - 1; i >= 0; i--)
        {
            if (!predicate(_items[i].Code)) continue;
            removed.Add(_items[i].Code);
            _items.RemoveAt(i);
        }
        return removed;
    }
}
