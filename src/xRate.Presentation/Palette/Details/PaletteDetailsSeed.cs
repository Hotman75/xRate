using xRate.Core.Currencies;

namespace xRate.Presentation.Palette.Details;

/// <summary>
/// Pair shown in the Details pane of a result or favorite row: <paramref name="Amount"/> in <paramref name="From"/>
/// converted at <paramref name="Rate"/> (fee and custom rate applied, as in the row title) to <paramref name="To"/>.
/// <paramref name="MarketRate"/>: rate before the fee when <paramref name="FeePercent"/> applies (Before / After fees);
/// <paramref name="AsOf"/>: date of a dated query. The pane is built from memory only
/// (<see cref="PaletteDetailsComposer.Build"/>), never by I/O.
/// </summary>
public sealed record PaletteDetailsSeed(
    CurrencyCode From,
    CurrencyCode To,
    double Amount,
    double Rate,
    double? MarketRate = null,
    double? FeePercent = null,
    DateOnly? AsOf = null)
{
    /// <summary>Amount converted at <see cref="Rate"/>.</summary>
    public double Converted => Amount * Rate;
}
