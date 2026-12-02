using xRate.Core.Currencies;
using xRate.Core.Parsing;

namespace xRate.Presentation.Board;

/// <summary>
/// Multi-currency total typed in the source amount (phase 7b §2.7, "100 USD + 50 GBP = 151.20 EUR"): the amount of the
/// board is the total in the source currency; the source does not change.
/// </summary>
/// <param name="Terms">Terms of the query, in input order (a term without currency is in the source currency).</param>
/// <param name="Total">Total in <paramref name="Currency"/>.</param>
/// <param name="Currency">Currency of the total (the source).</param>
/// <param name="Target">Target typed ("… to jpy"), selected when it is a favorite; null when none.</param>
public sealed record BoardQuerySummary(
    IReadOnlyList<ConversionTerm> Terms,
    double Total,
    CurrencyCode Currency,
    CurrencyCode? Target)
{
    /// <summary>Value equality, terms compared one by one (a new parse of the same text gives an equal summary).</summary>
    public bool Equals(BoardQuerySummary? other) =>
        other is not null
        && Total.Equals(other.Total)
        && Currency == other.Currency
        && Target == other.Target
        && Terms.SequenceEqual(other.Terms);

    public override int GetHashCode() => HashCode.Combine(Terms.Count, Total, Currency, Target);
}
