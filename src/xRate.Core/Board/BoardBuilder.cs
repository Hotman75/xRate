using xRate.Core.Charting;
using xRate.Core.Currencies;
using xRate.Core.History;
using xRate.Core.Settings;

namespace xRate.Core.Board;

/// <summary>
/// Builds the favorites list of the main screen (converted amount, rate, 7-day change, sparkline)
/// and handles the "reverse input": an amount typed in a favorite row recalculates the source amount.
/// </summary>
public static class BoardBuilder
{
    /// <summary>
    /// One <see cref="FavoriteQuote"/> per favorite, in the same order.
    /// </summary>
    /// <param name="source">Source currency.</param>
    /// <param name="amount">Source amount; null (or not finite) when the input is invalid: amounts are then null, rates are kept.</param>
    /// <param name="favorites">Favorite currencies, in display order.</param>
    /// <param name="rateOf">Rate (from, to): 1 from = rate × to; null when unknown. Not called when a favorite is the source (rate 1).</param>
    /// <param name="marketRateOf">Market rate before fees and custom rates (<see cref="FavoriteQuote.MarketRate"/>); null = same as <paramref name="rateOf"/>.</param>
    /// <param name="sparklines">Series of <paramref name="trendPeriod"/> per quote code (uppercase), base = <paramref name="source"/>; series of another pair are ignored.</param>
    /// <param name="temporaryCount">
    /// Number of temporary currencies at the head of <paramref name="favorites"/>:
    /// their quotes get <see cref="FavoriteQuote.IsTemporary"/>. Clamped to [0, favorites.Count].
    /// </param>
    /// <param name="trendPeriod">Period covered by <paramref name="sparklines"/> and the change percentage (1 week by default).</param>
    public static IReadOnlyList<FavoriteQuote> Build(
        CurrencyCode source,
        double? amount,
        IReadOnlyList<CurrencyInfo> favorites,
        Func<string, string, double?> rateOf,
        IReadOnlyDictionary<string, RateSeries>? sparklines,
        Func<string, string, double?>? marketRateOf = null,
        int temporaryCount = 0,
        TrendPeriod trendPeriod = TrendPeriod.Week)
    {
        ArgumentNullException.ThrowIfNull(favorites);
        ArgumentNullException.ThrowIfNull(rateOf);
        int temporaries = Math.Clamp(temporaryCount, 0, favorites.Count);
        var period = trendPeriod.OrDefault();

        double? validAmount = amount is { } a && double.IsFinite(a) ? a : null;
        var quotes = new FavoriteQuote[favorites.Count];
        for (int i = 0; i < favorites.Count; i++)
        {
            var currency = favorites[i];
            double? rate = RateOf(source, currency.Code, rateOf);
            double? converted = rate is { } r && validAmount is { } v ? v * r : null;
            var series = SparklineOf(source, currency.Code, sparklines);
            double? change = series is null ? null : TrendCalculator.ComputeOver(series.Points, period)?.ChangePercent;
            double? market = marketRateOf is null ? rate : RateOf(source, currency.Code, marketRateOf);
            quotes[i] = new FavoriteQuote(currency, converted, rate, change, series)
            {
                MarketRate = market,
                IsTemporary = i < temporaries,
                ChangePeriod = period,
            };
        }
        return quotes;
    }

    /// <summary>
    /// Source amount matching <paramref name="rowAmount"/> typed in the row of <paramref name="favorite"/>
    /// (rowAmount / rate). Null when the rate is unknown or not positive, or when the amount is not finite.
    /// </summary>
    public static double? SourceAmountFromRow(
        CurrencyCode source,
        CurrencyCode favorite,
        double rowAmount,
        Func<string, string, double?> rateOf)
    {
        ArgumentNullException.ThrowIfNull(rateOf);
        if (!double.IsFinite(rowAmount)) return null;

        double? rate = RateOf(source, favorite, rateOf);
        if (rate is not { } r || r <= 0) return null;

        double result = rowAmount / r;
        return double.IsFinite(result) ? result : null;
    }

    /// <summary>
    /// Reverse input: <paramref name="rowAmount"/> typed in the row of <paramref name="editedFavorite"/>
    /// gives the new source amount and recalculates every row; the edited row shows exactly the typed amount
    /// (no rounding drift). Null when the source amount cannot be computed (see <see cref="SourceAmountFromRow"/>).
    /// <paramref name="temporaryCount"/>: temporary rows at the head of <paramref name="favorites"/> (see <see cref="Build"/>).
    /// <paramref name="trendPeriod"/>: period of <paramref name="sparklines"/> (see <see cref="Build"/>).
    /// </summary>
    public static BoardRowEdit? ApplyRowEdit(
        CurrencyCode source,
        CurrencyCode editedFavorite,
        double rowAmount,
        IReadOnlyList<CurrencyInfo> favorites,
        Func<string, string, double?> rateOf,
        IReadOnlyDictionary<string, RateSeries>? sparklines,
        Func<string, string, double?>? marketRateOf = null,
        int temporaryCount = 0,
        TrendPeriod trendPeriod = TrendPeriod.Week)
    {
        ArgumentNullException.ThrowIfNull(favorites);
        if (SourceAmountFromRow(source, editedFavorite, rowAmount, rateOf) is not { } sourceAmount) return null;

        var quotes = Build(source, sourceAmount, favorites, rateOf, sparklines, marketRateOf, temporaryCount, trendPeriod);
        var adjusted = new FavoriteQuote[quotes.Count];
        for (int i = 0; i < quotes.Count; i++)
        {
            var q = quotes[i];
            adjusted[i] = Same(q.Currency.Code, editedFavorite) ? q with { Amount = rowAmount } : q;
        }
        return new BoardRowEdit(sourceAmount, adjusted);
    }

    private static double? RateOf(CurrencyCode source, CurrencyCode quote, Func<string, string, double?> rateOf)
    {
        if (Same(source, quote)) return 1.0;
        double? rate = rateOf(source.Value, quote.Value);
        return rate is { } r && double.IsFinite(r) && r > 0 ? r : null;
    }

    private static RateSeries? SparklineOf(CurrencyCode source, CurrencyCode quote, IReadOnlyDictionary<string, RateSeries>? sparklines)
    {
        if (sparklines is null || !sparklines.TryGetValue(quote.Value, out var series) || series is null) return null;
        return Same(series.Base, source) && Same(series.Quote, quote) ? series : null;
    }

    private static bool Same(CurrencyCode a, CurrencyCode b) =>
        string.Equals(a.Value, b.Value, StringComparison.OrdinalIgnoreCase);
}
