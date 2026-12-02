using xRate.Core.Currencies;
using xRate.Presentation.Board;

namespace xRate.Presentation.Conversions;

/// <summary>
/// Defaults of a free-text conversion (clipboard shortcut, quick convert, phase 7b §2.3 and §2.4): currency of an
/// amount typed without code, target when none is named, date of the rates when the text has no date clause.
/// </summary>
/// <param name="Source">Currency of a term without code (board source).</param>
/// <param name="Target">Target when the text names none (selected favorite, else the first one, else the source).</param>
/// <param name="AsOf">Date of the board (session mode) used when the text has no clause; null = current rates.</param>
public sealed record ConversionDefaults(CurrencyCode Source, CurrencyCode Target, DateOnly? AsOf = null)
{
    /// <summary>Defaults read from the board: source, selected favorite (else the first, else the source), date.</summary>
    public static ConversionDefaults FromBoard(BoardState state)
    {
        ArgumentNullException.ThrowIfNull(state);
        CurrencyCode target = state.Selected
            ?? (state.Quotes.Count > 0 ? state.Quotes[0].Currency.Code : state.Source);
        return new ConversionDefaults(state.Source, target, state.Context.AsOf);
    }
}
