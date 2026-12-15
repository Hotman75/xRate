using System.Globalization;
using xRate.Presentation.Board;
using static xRate.Presentation.Tests.Board.BoardTestContext;

namespace xRate.Presentation.Tests.Board;

/// <summary>When the source amount counts as computed (its value is then shown next to the input).</summary>
public class SourceComputationTests
{
    private static readonly DateOnly Today = new(2026, 6, 15);

    private static bool IsComputed(string text, string culture = "en-US")
    {
        var c = CultureInfo.GetCultureInfo(culture);
        var input = AmountInputEvaluator.EvaluateBoard(text, c, Today);
        return SourceComputation.IsComputed(text, input.Source.Amount, c, Today);
    }

    [Theory]
    [InlineData("120+35*2")]
    [InlineData("120 + 35 eur")]
    [InlineData("100-20")]
    [InlineData("100−20")]
    [InlineData("3×4")]
    [InlineData("10÷4")]
    [InlineData("2^3")]
    [InlineData("-5+3")]
    [InlineData("120+35*")]
    [InlineData("120+")]
    [InlineData("2k")]
    [InlineData("1.5m usd")]
    [InlineData("15% of 200")]
    [InlineData("50%")]
    [InlineData("100+20 usd on 2024-03-01")]
    [InlineData("120 + eur 35")]
    [InlineData("100 + usd 50")]
    [InlineData("120*(3+2)")]
    [InlineData("1k+2k")]
    public void Calculation_IsComputed(string text) => Assert.True(IsComputed(text));

    [Theory]
    [InlineData("")]
    [InlineData("  ")]
    [InlineData("1250")]
    [InlineData("1,250.50")]
    [InlineData("-5")]
    [InlineData("+5")]
    [InlineData("100 usd")]
    [InlineData("$100")]
    [InlineData("usd")]
    [InlineData("100 usd to eur")]
    [InlineData("100 usd/eur")]
    [InlineData("100 m")]
    [InlineData("100 usd on 2024-03-01")]
    [InlineData("100 usd on 2024-")]
    [InlineData("100 usd on 2024-0")]
    [InlineData("100 usd on 03/")]
    [InlineData("100 usd @ 2024-0")]
    [InlineData("100 usd on 2024-03-01 to eur")]
    [InlineData("100 usd -> eur")]
    [InlineData("100 -> eur")]
    [InlineData("100 usd -> eur/gbp")]
    [InlineData("100€/$")]
    [InlineData("100 usd/€")]
    [InlineData("100 usd/eur/gbp")]
    [InlineData("10/0")]
    public void PlainOrInvalid_IsNotComputed(string text) => Assert.False(IsComputed(text));

    [Fact]
    public void GroupedNumber_French_IsNotComputed() => Assert.False(IsComputed("1 250,50", "fr-FR"));

    [Fact]
    public void Board_PublishesIt_AndClearsItForAPlainNumber()
    {
        using var ctx = new BoardTestContext();
        var board = ctx.Create();

        board.SetSourceText("120+35*2");
        Assert.True(board.State.IsComputed);
        Assert.Equal(190, board.State.Amount);

        board.SetSourceText("100 usd + 50 gbp");
        Assert.True(board.State.IsComputed);

        board.SetSourceText("usd 100 + gbp 50");
        Assert.True(board.State.IsComputed);

        board.SetSourceText("190");
        Assert.False(board.State.IsComputed);
    }

    [Fact]
    public void Board_RowDriving_IsNotComputed()
    {
        using var ctx = new BoardTestContext();
        var board = ctx.Create();
        board.SetSourceText("120+35*2");

        board.SetRowText(Usd, "50");

        Assert.False(board.State.Driver.IsSource);
        Assert.False(board.State.IsComputed);
    }
}
