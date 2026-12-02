using xRate.Core.Conversions;

namespace xRate.Presentation.Tests.Fakes;

/// <summary>Historique des conversions en mémoire (même règle que le magasin : doublon consécutif ignoré, 200 entrées).</summary>
internal sealed class FakeConversionHistory : IConversionHistory
{
    private readonly List<ConversionRecord> _items = [];

    public IReadOnlyList<ConversionRecord> Items => _items.ToArray();

    public event EventHandler? Changed;

    /// <summary>Exception levée par <see cref="AddAsync"/> (disque plein) ; null = succès.</summary>
    public Exception? AddFailure { get; set; }

    public int ClearCount { get; private set; }

    public Task<bool> AddAsync(ConversionRecord record, CancellationToken ct = default)
    {
        if (AddFailure is { } failure) return Task.FromException<bool>(failure);
        if (_items.Count > 0 && _items[0].IsSameConversion(record)) return Task.FromResult(false);
        _items.Insert(0, record);
        if (_items.Count > IConversionHistory.MaxItems) _items.RemoveAt(_items.Count - 1);
        Changed?.Invoke(this, EventArgs.Empty);
        return Task.FromResult(true);
    }

    public Task<bool> RemoveAsync(ConversionRecord record, CancellationToken ct = default)
    {
        bool removed = _items.Remove(record);
        if (removed) Changed?.Invoke(this, EventArgs.Empty);
        return Task.FromResult(removed);
    }

    public Task ClearAsync(CancellationToken ct = default)
    {
        ClearCount++;
        _items.Clear();
        Changed?.Invoke(this, EventArgs.Empty);
        return Task.CompletedTask;
    }
}
