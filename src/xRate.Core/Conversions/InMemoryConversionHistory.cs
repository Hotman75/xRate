namespace xRate.Core.Conversions;

/// <summary>
/// <see cref="IConversionHistory"/> kept in memory only (demo mode; also a stand-in for the real mode until the
/// conversions.json store is plugged in). Nothing is ever written.
/// </summary>
internal sealed class InMemoryConversionHistory : IConversionHistory
{
    private readonly Lock _lock = new();
    private readonly List<ConversionRecord> _items = [];

    public IReadOnlyList<ConversionRecord> Items
    {
        get
        {
            lock (_lock) return [.. _items];
        }
    }

    public event EventHandler? Changed;

    public Task<bool> AddAsync(ConversionRecord record, CancellationToken ct = default)
    {
        ArgumentNullException.ThrowIfNull(record);
        ct.ThrowIfCancellationRequested();
        lock (_lock)
        {
            if (_items.Count > 0 && _items[0].IsSameConversion(record)) return Task.FromResult(false);

            _items.Insert(0, record);
            if (_items.Count > IConversionHistory.MaxItems)
                _items.RemoveRange(IConversionHistory.MaxItems, _items.Count - IConversionHistory.MaxItems);
        }
        Changed?.Invoke(this, EventArgs.Empty);
        return Task.FromResult(true);
    }

    public Task<bool> RemoveAsync(ConversionRecord record, CancellationToken ct = default)
    {
        ArgumentNullException.ThrowIfNull(record);
        ct.ThrowIfCancellationRequested();
        bool removed;
        lock (_lock) removed = _items.Remove(record);
        if (removed) Changed?.Invoke(this, EventArgs.Empty);
        return Task.FromResult(removed);
    }

    public Task ClearAsync(CancellationToken ct = default)
    {
        ct.ThrowIfCancellationRequested();
        bool cleared;
        lock (_lock)
        {
            cleared = _items.Count > 0;
            _items.Clear();
        }
        if (cleared) Changed?.Invoke(this, EventArgs.Empty);
        return Task.CompletedTask;
    }
}
