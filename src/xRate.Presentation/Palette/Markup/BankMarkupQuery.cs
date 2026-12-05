using xRate.Core.Currencies;
using xRate.Core.Parsing;

namespace xRate.Presentation.Palette.Markup;

/// <summary>
/// "112 eur = 120 usd" read by <see cref="BankMarkupReader"/>: what was paid and received, and the date of the market
/// rate (<paramref name="AsOf"/>, null = current rates). <paramref name="Expression"/>: text as typed.
/// </summary>
public sealed record BankMarkupQuery(
    double Paid,
    CurrencyCode PaidCurrency,
    double Received,
    CurrencyCode ReceivedCurrency,
    DateOnly? AsOf,
    string Expression)
{
    /// <summary>
    /// Convert intent of the paid amount to the received currency (same pair and date, so the rate acquisition and the
    /// pending row work unchanged), carrying this query in <see cref="PaletteIntent.BankMarkup"/>.
    /// </summary>
    public PaletteIntent ToIntent()
    {
        var query = new ConversionQuery([new ConversionTerm(Paid, PaidCurrency)], ReceivedCurrency, Expression) { AsOf = AsOf };
        return new PaletteIntent(PaletteIntentKind.Convert, query) { BankMarkup = this };
    }
}
