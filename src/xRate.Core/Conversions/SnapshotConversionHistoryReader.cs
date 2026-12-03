namespace xRate.Core.Conversions;

/// <summary>
/// Conversion history reader over an in-memory <see cref="IConversionHistory"/> (demo mode: sample entries or empty);
/// nothing read from disk.
/// </summary>
internal sealed class SnapshotConversionHistoryReader : IConversionHistoryReader
{
    private readonly IConversionHistory _history;

    public SnapshotConversionHistoryReader(IConversionHistory history)
    {
        ArgumentNullException.ThrowIfNull(history);
        _history = history;
    }

    public IReadOnlyList<ConversionRecord> Read() => _history.Items;
}
