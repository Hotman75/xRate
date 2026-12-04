namespace xRate.Core.Conversions;

/// <summary>
/// Lot E (E3): read-only access to the conversion history for the Command Palette extension. Re-reads its source on
/// every call (the app may have added, removed or cleared entries since). Never writes, never throws.
/// </summary>
public interface IConversionHistoryReader
{
    /// <summary>Entries as of now, newest first (at most <see cref="IConversionHistory.MaxItems"/>); empty when unavailable.</summary>
    IReadOnlyList<ConversionRecord> Read();
}
