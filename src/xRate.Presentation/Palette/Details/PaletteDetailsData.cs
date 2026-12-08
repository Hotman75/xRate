using xRate.Core.Currencies;
using xRate.Core.History;
using xRate.Core.Models;

namespace xRate.Presentation.Palette.Details;

/// <summary>
/// What is known in memory when a Details pane is built: <paramref name="Sync"/> (source, rates date, fetch time and
/// status of the shown rates), the 30-day <paramref name="Series"/> of the pair (null while not loaded) and the clocks.
/// </summary>
public sealed record PaletteDetailsData(ConversionResult? Sync, RateSeries? Series, DateTime NowUtc, DateOnly Today)
{
    /// <summary>Currency names (the "converted to US dollar" line); null: built-in English names.</summary>
    public ICurrencyCatalog? Catalog { get; init; }
}
