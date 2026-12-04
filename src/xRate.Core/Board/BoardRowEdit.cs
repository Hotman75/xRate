namespace xRate.Core.Board;

/// <summary>Result of an amount typed in a favorite row ("reverse input").</summary>
/// <param name="SourceAmount">New amount of the source currency (row amount / rate).</param>
/// <param name="Quotes">All rows recalculated from <paramref name="SourceAmount"/>; the edited row keeps exactly the typed amount.</param>
public sealed record BoardRowEdit(double SourceAmount, IReadOnlyList<FavoriteQuote> Quotes);
