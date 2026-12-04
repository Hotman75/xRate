using xRate.Core.Currencies;
using xRate.Core.Parsing;

namespace xRate.Presentation.Board;

/// <summary>
/// Source input read: v1 reading (<see cref="Source"/>), multi-currency query and date of the
/// final clause.
/// </summary>
/// <param name="Source">V1 reading of the text without its date clause; null amount for a multi-currency query.</param>
/// <param name="Query">Query with several currencies ("100 usd + 50 gbp"); null for a v1 input.</param>
/// <param name="AsOf">Date of the final clause ("... on 2024-03-01"); null without a clause or for "today".</param>
/// <param name="Target">
/// Target currency typed in the text ("150 eur usd", "100 usd to jpy", "… to jpy" of a multi-currency query), read by
/// <see cref="QueryParser"/> (whole tokens only); null when none.
/// </param>
internal readonly record struct BoardInput(SourceInput Source, ConversionQuery? Query, DateOnly? AsOf, CurrencyCode? Target = null);
