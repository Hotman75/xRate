using xRate.Presentation.Board;
using xRate.Presentation.Tests.Fakes;
using static xRate.Presentation.Tests.Board.BoardTestContext;

namespace xRate.Presentation.Tests.Board;

/// <summary>
/// Revue phase 7b : la clause de date n'est jamais mémorisée (LastAmountText), le « × » de la date retire la clause
/// du texte, et l'épingle d'une ligne détache la date de la saisie.
/// </summary>
public class BoardControllerDateClauseTextTests
{
    private static readonly DateOnly March1 = new(2024, 3, 1);

    private static double? AmountOf(BoardState state, xRate.Core.Currencies.CurrencyCode code) =>
        state.Quotes.Single(q => q.Currency.Code == code).Amount;

    private static void Script(BoardTestContext ctx)
    {
        ctx.Historical.Rates[FakeHistoricalRates.Key("EUR", "USD", March1)] = 1.08;
        ctx.Historical.Rates[FakeHistoricalRates.Key("EUR", "GBP", March1)] = 0.86;
        ctx.Historical.Rates[FakeHistoricalRates.Key("EUR", "JPY", March1)] = 162;
        ctx.Historical.Rates[FakeHistoricalRates.Key("EUR", "CHF", March1)] = 0.95;
    }

    [Fact]
    public async Task LastAmountText_IsSavedWithoutTheDateClause()
    {
        using var ctx = new BoardTestContext();
        Script(ctx);
        var board = ctx.CreateDated();

        board.SetSourceText("200 on 2024-03-01");
        await ctx.Updater.FlushAsync();

        Assert.Equal(March1, board.State.Context.AsOf);
        Assert.Equal("200 on 2024-03-01", board.State.SourceText);
        Assert.Equal("200", ctx.Preferences.Current.LastAmountText);
    }

    [Fact]
    public void Relaunch_WithAClauseInTheSavedText_IsNeverDated()
    {
        var p = DefaultPreferences();
        p.LastAmountText = "200 on 2024-03-01";
        using var ctx = new BoardTestContext(p);
        Script(ctx);
        var board = ctx.CreateDated();

        Assert.Null(board.State.Context.AsOf);
        Assert.Equal("200", board.State.SourceText);
        Assert.Equal(220, AmountOf(board.State, Usd)!.Value, Tolerance);
    }

    [Fact]
    public void RemoveDate_FromInput_RemovesTheClause_AndRepublishesTheText()
    {
        using var ctx = new BoardTestContext();
        Script(ctx);
        var board = ctx.CreateDated();
        board.SetSourceText("200 on 2024-03-01");
        ctx.TakeCount();

        board.SetAsOf(null);

        Assert.Null(board.State.Context.AsOf);
        Assert.Equal("200", board.State.SourceText);
        Assert.Equal(200, board.State.Amount);
        Assert.Equal(220, AmountOf(board.State, Usd)!.Value, Tolerance);
        Assert.Equal(1, ctx.TakeCount());
    }

    [Fact]
    public void RemoveDate_ChosenBySetAsOf_LeavesTheTextAlone()
    {
        using var ctx = new BoardTestContext();
        Script(ctx);
        var board = ctx.CreateDated();
        board.SetSourceText("50");
        board.SetAsOf(March1);

        board.SetAsOf(null);

        Assert.Equal("50", board.State.SourceText);
        Assert.Null(board.State.Context.AsOf);
    }

    [Fact]
    public void Pin_DetachesTheDateFromTheInput()
    {
        using var ctx = new BoardTestContext();
        Script(ctx);
        var board = ctx.CreateDated();
        board.SetSourceText("200 on 2024-03-01");

        Assert.True(board.SetRowText(Usd, "108"));
        // La clause a quitté le texte (montant formaté) ; la date reste.
        Assert.Equal(March1, board.State.Context.AsOf);
        Assert.Equal(100, board.State.Amount!.Value, Tolerance);

        // Une saisie sans clause ne retire plus la date : elle est pilotée par la pastille (SetAsOf).
        board.SetSourceText("50");
        Assert.Equal(March1, board.State.Context.AsOf);
        Assert.Equal(54, AmountOf(board.State, Usd)!.Value, Tolerance);

        board.SetAsOf(null);
        Assert.Null(board.State.Context.AsOf);
        Assert.Equal("50", board.State.SourceText);
    }
}
