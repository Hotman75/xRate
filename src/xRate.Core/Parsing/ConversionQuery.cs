using xRate.Core.Currencies;

namespace xRate.Core.Parsing;

/// <summary>
/// Parsed query such as "100 usd + 50 eur in gbp": terms added together,
/// then converted to <paramref name="Target"/>.
/// </summary>
/// <param name="Terms">Terms in input order (at least one).</param>
/// <param name="Target">Target currency ("in gbp", "to gbp"); null = not specified (use the default target).</param>
/// <param name="Expression">Original text of the query.</param>
public sealed partial record ConversionQuery(IReadOnlyList<ConversionTerm> Terms, CurrencyCode? Target, string Expression)
{
    /// <summary>
    /// Date of the rates to use ("… on 2024-03-01"); null = current rates (no date clause, or today).
    /// Set from the date clause read by <see cref="QueryDateParser"/>; a dated query never falls back to the current rates.
    /// </summary>
    public DateOnly? AsOf { get; init; }

    /// <summary>Largest number of distinct targets after the connector (<see cref="Target"/> plus <see cref="ExtraTargets"/>).</summary>
    public const int MaxTargets = 5;

    /// <summary>
    /// Targets after the first one ("100 usd to eur, gbp, jpy" → GBP, JPY), distinct, in input order; empty for a
    /// single target. <see cref="Target"/> stays the first one, so callers unaware of this list keep working.
    /// </summary>
    public IReadOnlyList<CurrencyCode> ExtraTargets { get; init; } = [];

    /// <summary>All the targets: <see cref="Target"/> then <see cref="ExtraTargets"/>; empty when there is no target.</summary>
    public IReadOnlyList<CurrencyCode> Targets =>
        Target is { } first ? [first, .. ExtraTargets] : [];

    /// <summary>
    /// True for an amount without any currency ("100", "10+5", "15% of 200"): no term names a currency and there is
    /// no target. The parse is the same as before (terms with a null currency, null target); this flag only names it,
    /// so that a page can convert the amount to the favorites instead of the default pair.
    /// </summary>
    public bool IsAmountOnly => Target is null && Terms.All(t => t.Currency is null);
}
