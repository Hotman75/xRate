namespace xRate.Core.Conversions;

/// <summary>
/// Reads conversions.json (written by the app's <see cref="ConversionHistoryStore"/>) on every <see cref="Read"/>, with
/// the same tolerant loading: missing, unreadable or corrupted file = empty list, invalid entries skipped. Never writes
/// the file nor creates its folder (the extension does not record conversions).
/// </summary>
public sealed class ConversionHistoryReader : IConversionHistoryReader
{
    private readonly string _path;

    /// <param name="path">Path of conversions.json.</param>
    public ConversionHistoryReader(string path)
    {
        ArgumentException.ThrowIfNullOrEmpty(path);
        _path = path;
    }

    public IReadOnlyList<ConversionRecord> Read()
    {
        try
        {
            return ConversionHistoryStore.Load(_path);
        }
#pragma warning disable CA1031 // Read-only view: any failure reads as an empty history.
        catch (Exception ex)
#pragma warning restore CA1031
        {
            System.Diagnostics.Debug.WriteLine($"ConversionHistoryReader: '{_path}' unreadable: {ex.Message}");
            return [];
        }
    }
}
