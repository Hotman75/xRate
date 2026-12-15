using System.Globalization;
using xRate.Presentation.Abstractions;
using xRate.Presentation.Board;

namespace xRate.Presentation.Formatting;

/// <summary>Result of the calculation typed in the source amount, shown next to the input.</summary>
internal static class ComputedAmountFormatter
{
    /// <summary>"= 190.00".</summary>
    public static string Text(BoardState state, CultureInfo culture) => $"= {AmountFormatter.Format(state.Amount, culture)}";

    /// <summary>"Result: 190.00 EUR" (accessible name).</summary>
    public static string Label(BoardState state, CultureInfo culture, IAppTexts texts) =>
        texts.ComputedAmount(AmountFormatter.Format(state.Amount, culture), state.Source.Value);
}
