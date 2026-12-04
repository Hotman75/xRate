namespace xRate.Core.Conversions;

/// <summary>Conversion history reader without a source (services built without one): always empty.</summary>
internal sealed class EmptyConversionHistoryReader : IConversionHistoryReader
{
    public static EmptyConversionHistoryReader Instance { get; } = new();

    private EmptyConversionHistoryReader()
    {
    }

    public IReadOnlyList<ConversionRecord> Read() => [];
}
