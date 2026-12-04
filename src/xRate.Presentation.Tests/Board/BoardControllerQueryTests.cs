using xRate.Presentation.Board;
using static xRate.Presentation.Tests.Board.BoardTestContext;

namespace xRate.Presentation.Tests.Board;

/// <summary>Phase 7b §2.7 : total multi-devises dans la carte source ; saisies v1 inchangées.</summary>
public class BoardControllerQueryTests
{
    private static double? AmountOf(BoardState state, xRate.Core.Currencies.CurrencyCode code) =>
        state.Quotes.Single(q => q.Currency.Code == code).Amount;

    [Fact]
    public void MixedQuery_TotalInSource_SourceUnchanged()
    {
        using var ctx = new BoardTestContext();
        var board = ctx.Create();

        board.SetSourceText("100 usd + 50 gbp");

        double total = 100 / 1.1 + 50 / 0.85;
        Assert.Equal(Eur, board.State.Source);
        Assert.Equal(total, board.State.Amount!.Value, 1e-6);
        Assert.Null(board.State.Error);
        var summary = Assert.IsType<BoardQuerySummary>(board.State.Query);
        Assert.Equal(Eur, summary.Currency);
        Assert.Equal(total, summary.Total, 1e-6);
        Assert.Equal(2, summary.Terms.Count);
        Assert.Null(summary.Target);
        Assert.Equal(total * 1.1, AmountOf(board.State, Usd)!.Value, 1e-6);
    }

    [Fact]
    public void MixedQuery_TargetFavorite_IsSelected()
    {
        using var ctx = new BoardTestContext();
        var board = ctx.Create();

        board.SetSourceText("100 usd + 50 gbp to jpy");

        Assert.Equal(Jpy, board.State.Selected);
        Assert.Equal(Jpy, board.State.Query!.Target);
        Assert.Equal(Eur, board.State.Source);
    }

    [Fact]
    public void MixedQuery_UnknownTermRate_NoAmountNoSummary()
    {
        using var ctx = new BoardTestContext();
        var board = ctx.Create();

        board.SetSourceText("100 usd + 50 chf");

        Assert.Null(board.State.Amount);
        Assert.Null(board.State.Query);
        Assert.Null(board.State.Error);
    }

    [Fact]
    public void MixedQuery_ThenPlainInput_SummaryCleared()
    {
        using var ctx = new BoardTestContext();
        var board = ctx.Create();
        board.SetSourceText("100 usd + 50 gbp");

        board.SetSourceText("100");

        Assert.Null(board.State.Query);
        Assert.Equal(100, board.State.Amount);
    }

    [Fact]
    public void MixedQuery_RowEdit_DropsSummary()
    {
        using var ctx = new BoardTestContext();
        var board = ctx.Create();
        board.SetSourceText("100 usd + 50 gbp");

        Assert.True(board.SetRowText(Usd, "110"));

        Assert.Null(board.State.Query);
        Assert.Equal(100, board.State.Amount!.Value, Tolerance);
    }

    [Theory]
    [InlineData("100 usd", "USD", 100)]
    [InlineData("100+50", "EUR", 150)]
    [InlineData("12.5", "EUR", 12.5)]
    [InlineData("100 usd + 50", "USD", 150)]
    [InlineData("usd", "USD", 1)]
    public void V1Inputs_Unchanged(string text, string source, double amount)
    {
        using var ctx = new BoardTestContext();
        var board = ctx.Create();

        board.SetSourceText(text);

        Assert.Equal(source, board.State.Source.Value);
        Assert.Equal(amount, board.State.Amount!.Value, Tolerance);
        Assert.Null(board.State.Query);
        Assert.Null(board.State.Context.AsOf);
    }

    [Fact]
    public void V1Division_IsNotADate()
    {
        using var ctx = new BoardTestContext();
        var board = ctx.Create();

        board.SetSourceText("10/4/2");

        Assert.Equal(1.25, board.State.Amount!.Value, Tolerance);
        Assert.Null(board.State.Context.AsOf);
    }

    [Theory]
    [InlineData("abc", BoardInputError.None)]
    [InlineData("10/0", BoardInputError.DivisionByZero)]
    public void V1Errors_Unchanged(string text, BoardInputError kind)
    {
        using var ctx = new BoardTestContext();
        var board = ctx.Create();
        var expected = AmountInputEvaluator.EvaluateSource(text, System.Globalization.CultureInfo.InvariantCulture);

        board.SetSourceText(text);

        Assert.Equal(expected.Error, board.State.ErrorKind);
        Assert.Equal(kind, board.State.ErrorKind);
    }
}
