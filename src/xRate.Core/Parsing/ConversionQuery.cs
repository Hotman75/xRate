using xRate.Core.Currencies;

namespace xRate.Core.Parsing;

/// <summary>
/// Parsed query such as "100 usd + 50 eur in gbp": terms added together,
/// then converted to <paramref name="Target"/>.
/// </summary>
/// <param name="Terms">Terms in input order (at least one).</param>
/// <param name="Target">Target currency ("in gbp", "to gbp"); null = not specified (use the default target).</param>
/// <param name="Expression">Original text of the query.</param>
public sealed record ConversionQuery(IReadOnlyList<ConversionTerm> Terms, CurrencyCode? Target, string Expression)
{
    /// <summary>
    /// Date of the rates to use ("… on 2024-03-01", phase 7b); null = current rates (no date clause, or today).
    /// Set from the date clause read by <see cref="QueryDateParser"/>; a dated query never falls back to the current rates.
    /// </summary>
    public DateOnly? AsOf { get; init; }
}
