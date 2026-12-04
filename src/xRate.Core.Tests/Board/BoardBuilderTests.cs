using xRate.Core.Board;
using xRate.Core.History;
using static xRate.Core.Tests.Board.BoardTestData;

namespace xRate.Core.Tests.Board;

public class BoardBuilderTests
{
    private const double Tolerance = 1e-9;

    [Fact]
    public void Build_ConvertsAmountForEachFavorite_InOrder()
    {
        var quotes = BoardBuilder.Build(Eur, 1250, Favorites, RateOf, null);

        Assert.Equal(["USD", "GBP", "JPY", "CHF", "XAU"], quotes.Select(q => q.Currency.Code.Value));
        Assert.Equal(1371.125, quotes[0].Amount!.Value, Tolerance);
        Assert.Equal(1043.75, quotes[1].Amount!.Value, Tolerance);
        Assert.Equal(205312.0, quotes[2].Amount!.Value, Tolerance);
        Assert.Equal(1162.5, quotes[3].Amount!.Value, Tolerance);
        Assert.Equal(0.4821, quotes[4].Amount!.Value, Tolerance);
        Assert.Equal(1.0969, quotes[0].Rate);
    }

    [Fact]
    public void Build_TemporaryCount_MarksHeadRowsOnly()
    {
        var quotes = BoardBuilder.Build(Eur, 1250, Favorites, RateOf, null, temporaryCount: 2);

        Assert.Equal([true, true, false, false, false], quotes.Select(q => q.IsTemporary));
        Assert.Equal(1371.125, quotes[0].Amount!.Value, Tolerance);
    }

    [Theory]
    [InlineData(0, 0)]
    [InlineData(-3, 0)]
    [InlineData(99, 5)]
    public void Build_TemporaryCount_Clamped(int temporaryCount, int expected)
    {
        var quotes = BoardBuilder.Build(Eur, 1, Favorites, RateOf, null, temporaryCount: temporaryCount);

        Assert.Equal(expected, quotes.Count(q => q.IsTemporary));
    }

    [Fact]
    public void ApplyRowEdit_TemporaryCount_KeptOnEveryRow()
    {
        var edit = BoardBuilder.ApplyRowEdit(Eur, Favorites[0].Code, 100, Favorites, RateOf, null, temporaryCount: 1)!;

        Assert.True(edit.Quotes[0].IsTemporary);
        Assert.Equal(100, edit.Quotes[0].Amount);
        Assert.All(edit.Quotes.Skip(1), q => Assert.False(q.IsTemporary));
    }

    [Fact]
    public void Build_WithoutTemporaryCount_NoTemporary()
    {
        Assert.All(BoardBuilder.Build(Eur, 1, Favorites, RateOf, null), q => Assert.False(q.IsTemporary));
    }

    [Fact]
    public void Build_UnknownOrInvalidRate_AmountAndRateNull()
    {
        var quotes = BoardBuilder.Build(Eur, 10, [UsDollar, Pound, Yen], (_, to) => to switch
        {
            "USD" => null,
            "GBP" => 0,
            _ => double.NaN
        }, null);

        Assert.All(quotes, q => { Assert.Null(q.Amount); Assert.Null(q.Rate); });
    }

    [Theory]
    [InlineData(null)]
    [InlineData(double.NaN)]
    [InlineData(double.PositiveInfinity)]
    public void Build_InvalidAmount_AmountNullButRateKept(double? amount)
    {
        var quote = BoardBuilder.Build(Eur, amount, [UsDollar], RateOf, null)[0];

        Assert.Null(quote.Amount);
        Assert.Equal(1.0969, quote.Rate);
    }

    [Fact]
    public void Build_FavoriteIsSource_RateOneWithoutCallingRateFunction()
    {
        bool called = false;
        var quote = BoardBuilder.Build(Eur, 42, [Euro], (_, _) => { called = true; return null; }, null)[0];

        Assert.False(called);
        Assert.Equal(1.0, quote.Rate);
        Assert.Equal(42.0, quote.Amount);
    }

    [Fact]
    public void Build_Sparkline_Gives7DayChange()
    {
        // 8 points quotidiens : de 1,0925 (J-7) à 1,0969 (J).
        var series = Series(Eur, Usd, 1.0925, 1.0930, 1.0941, 1.0938, 1.0950, 1.0955, 1.0960, 1.0969);
        var sparklines = new Dictionary<string, RateSeries> { ["USD"] = series };

        var quote = BoardBuilder.Build(Eur, 1, [UsDollar, Pound], RateOf, sparklines);

        Assert.Same(series, quote[0].Sparkline);
        Assert.Equal((1.0969 - 1.0925) / 1.0925 * 100, quote[0].ChangePercent7d!.Value, Tolerance);
        Assert.Null(quote[1].Sparkline);
        Assert.Null(quote[1].ChangePercent7d);
    }

    [Fact]
    public void Build_SparklineOfAnotherPair_Ignored()
    {
        var stale = Series(Usd, Eur, 0.91, 0.92);   // ancienne source
        var quote = BoardBuilder.Build(Eur, 1, [UsDollar], RateOf, new Dictionary<string, RateSeries> { ["USD"] = stale })[0];

        Assert.Null(quote.Sparkline);
        Assert.Null(quote.ChangePercent7d);
    }

    [Fact]
    public void Build_SparklineWithOnePoint_NoChange()
    {
        var quote = BoardBuilder.Build(Eur, 1, [UsDollar], RateOf,
            new Dictionary<string, RateSeries> { ["USD"] = Series(Eur, Usd, 1.0969) })[0];

        Assert.NotNull(quote.Sparkline);
        Assert.Null(quote.ChangePercent7d);
    }

    [Fact]
    public void SourceAmountFromRow_ReversesConversion()
    {
        Assert.Equal(1250, BoardBuilder.SourceAmountFromRow(Eur, Usd, 1371.125, RateOf)!.Value, Tolerance);
        Assert.Equal(100, BoardBuilder.SourceAmountFromRow(Eur, Usd, 109.69, RateOf)!.Value, Tolerance);
        Assert.Equal(0.0, BoardBuilder.SourceAmountFromRow(Eur, Usd, 0, RateOf));
        Assert.Equal(7.5, BoardBuilder.SourceAmountFromRow(Eur, Eur, 7.5, RateOf));
    }

    [Fact]
    public void SourceAmountFromRow_UnknownRateOrInvalidAmount_Null()
    {
        Assert.Null(BoardBuilder.SourceAmountFromRow(Usd, Eur, 10, RateOf));            // taux inconnu
        Assert.Null(BoardBuilder.SourceAmountFromRow(Eur, Usd, 10, (_, _) => 0));       // taux nul
        Assert.Null(BoardBuilder.SourceAmountFromRow(Eur, Usd, 10, (_, _) => -1));      // taux négatif
        Assert.Null(BoardBuilder.SourceAmountFromRow(Eur, Usd, double.NaN, RateOf));
        Assert.Null(BoardBuilder.SourceAmountFromRow(Eur, Usd, double.PositiveInfinity, RateOf));
    }

    [Fact]
    public void ApplyRowEdit_RecalculatesSourceAndOtherRows_EditedRowKeepsTypedAmount()
    {
        var edit = BoardBuilder.ApplyRowEdit(Eur, CurrencyCodeOf("GBP"), 100, Favorites, RateOf, null)!;

        double source = 100 / 0.8350;
        Assert.Equal(source, edit.SourceAmount, Tolerance);
        Assert.Equal(100.0, edit.Quotes[1].Amount);                                   // exactement la saisie
        Assert.Equal(source * 1.0969, edit.Quotes[0].Amount!.Value, Tolerance);
        Assert.Equal(source * 164.2496, edit.Quotes[2].Amount!.Value, 1e-6);
        Assert.Equal(source * 0.9300, edit.Quotes[3].Amount!.Value, Tolerance);
    }

    [Fact]
    public void ApplyRowEdit_UnknownRate_Null()
    {
        Assert.Null(BoardBuilder.ApplyRowEdit(Eur, Usd, 100, Favorites, (_, _) => null, null));
    }

    private static xRate.Core.Currencies.CurrencyCode CurrencyCodeOf(string code) => xRate.Core.Currencies.CurrencyCode.Parse(code);
}
