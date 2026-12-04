using xRate.Presentation.Board;
using xRate.Presentation.Tests.Fakes;
using static xRate.Presentation.Tests.Board.BoardTestContext;

namespace xRate.Presentation.Tests.Board;

/// <summary>Phase 7b §2.2 : taux d'une date passée (SetAsOf, clause de la saisie) ; jamais le taux du jour.</summary>
public class BoardControllerDatedTests
{
    private static readonly DateOnly March1 = new(2024, 3, 1);

    private static double? AmountOf(BoardState state, xRate.Core.Currencies.CurrencyCode code) =>
        state.Quotes.Single(q => q.Currency.Code == code).Amount;

    private static void Script(BoardTestContext ctx, DateOnly date, double usd, double gbp, double jpy, double? chf = null)
    {
        ctx.Historical.Rates[FakeHistoricalRates.Key("EUR", "USD", date)] = usd;
        ctx.Historical.Rates[FakeHistoricalRates.Key("EUR", "GBP", date)] = gbp;
        ctx.Historical.Rates[FakeHistoricalRates.Key("EUR", "JPY", date)] = jpy;
        if (chf is { } c) ctx.Historical.Rates[FakeHistoricalRates.Key("EUR", "CHF", date)] = c;
    }

    private static BoardControllerOptions IsoDates(BoardTestContext ctx) =>
        new() { TimeProvider = ctx.Clock, FormatDate = d => d.ToString("yyyy-MM-dd", System.Globalization.CultureInfo.InvariantCulture) };

    [Fact]
    public void SetAsOf_WhileLoading_ShowsNoAmount_NeverTodaysRate()
    {
        using var ctx = new BoardTestContext();
        Script(ctx, March1, 1.08, 0.86, 162, 0.95);
        ctx.Historical.Hold = true;
        var board = ctx.CreateDated();

        board.SetAsOf(March1);

        Assert.Equal(March1, board.State.Context.AsOf);
        Assert.True(board.State.Context.IsLoadingDated);
        Assert.All(board.State.Quotes, q => Assert.Null(q.Amount));
        Assert.Equal(4, ctx.Historical.Requests.Count);
    }

    [Fact]
    public void SetAsOf_Loaded_UsesDatedRates()
    {
        using var ctx = new BoardTestContext();
        Script(ctx, March1, 1.08, 0.86, 162, 0.95);
        ctx.Historical.Hold = true;
        var board = ctx.CreateDated();
        board.SetAsOf(March1);
        ctx.TakeCount();

        ctx.Historical.ReleaseAll();

        Assert.False(board.State.Context.IsLoadingDated);
        Assert.Null(board.State.Context.DatedError);
        Assert.Equal(108, AmountOf(board.State, Usd)!.Value, Tolerance);
        Assert.Equal(16200, AmountOf(board.State, Jpy)!.Value, Tolerance);
        Assert.True(ctx.TakeCount() >= 1);
    }

    [Fact]
    public void SetAsOf_FromCache_DoesNotLoad()
    {
        using var ctx = new BoardTestContext();
        ctx.Historical.Cached[FakeHistoricalRates.Key("EUR", "USD", March1)] = 1.08;
        Script(ctx, March1, 1.08, 0.86, 162, 0.95);
        var board = ctx.CreateDated();

        board.SetAsOf(March1);

        Assert.Equal(108, AmountOf(board.State, Usd)!.Value, Tolerance);
        Assert.DoesNotContain(FakeHistoricalRates.Key("EUR", "USD", March1), ctx.Historical.Requests);
    }

    [Fact]
    public void SetAsOf_MissingRate_ReportsErrorAndNoAmount()
    {
        using var ctx = new BoardTestContext();
        Script(ctx, March1, 1.08, 0.86, 162); // CHF introuvable
        var board = ctx.CreateDated(IsoDates(ctx));

        board.SetAsOf(March1);

        Assert.Equal("No rate for CHF on 2024-03-01", board.State.Context.DatedError);
        Assert.Null(AmountOf(board.State, Chf));
        Assert.Equal(108, AmountOf(board.State, Usd)!.Value, Tolerance);
    }

    [Fact]
    public void SetAsOf_SelectedMissing_ErrorNamesSelectedFirst()
    {
        using var ctx = new BoardTestContext();
        var board = ctx.CreateDated(IsoDates(ctx));

        board.SetAsOf(March1);

        Assert.Equal("No rate for USD on 2024-03-01", board.State.Context.DatedError);
        Assert.All(board.State.Quotes, q => Assert.Null(q.Amount));
    }

    [Fact]
    public void SetAsOf_EarlierEffectiveDate_IsReported()
    {
        using var ctx = new BoardTestContext();
        Script(ctx, March1, 1.08, 0.86, 162, 0.95);
        ctx.Historical.Effective = new DateOnly(2024, 2, 29);
        var board = ctx.CreateDated();

        board.SetAsOf(March1);

        Assert.Equal(new DateOnly(2024, 2, 29), board.State.Context.EffectiveDate);
    }

    [Fact]
    public void SetAsOf_Today_IsCurrentRates()
    {
        using var ctx = new BoardTestContext();
        var board = ctx.CreateDated();

        board.SetAsOf(new DateOnly(2026, 11, 30));

        Assert.Same(BoardRateContext.None, board.State.Context);
        Assert.Equal(110, AmountOf(board.State, Usd)!.Value, Tolerance);
        Assert.Empty(ctx.Historical.Requests);
    }

    [Fact]
    public void SetAsOf_Future_IsAnError_WithoutRates()
    {
        using var ctx = new BoardTestContext();
        var board = ctx.CreateDated();

        board.SetAsOf(new DateOnly(2027, 1, 1));

        Assert.Equal("Date is in the future", board.State.Context.DatedError);
        Assert.All(board.State.Quotes, q => Assert.Null(q.Amount));
        Assert.Empty(ctx.Historical.Requests);
    }

    [Fact]
    public void SetAsOf_Null_BackToCurrentRates()
    {
        using var ctx = new BoardTestContext();
        Script(ctx, March1, 1.08, 0.86, 162, 0.95);
        var board = ctx.CreateDated();
        board.SetAsOf(March1);

        board.SetAsOf(null);

        Assert.Same(BoardRateContext.None, board.State.Context);
        Assert.Equal(110, AmountOf(board.State, Usd)!.Value, Tolerance);
    }

    [Fact]
    public void ExistingConstructor_DatedMode_NeverFallsBackToTodaysRate()
    {
        using var ctx = new BoardTestContext();
        var board = ctx.Create(new BoardControllerOptions { TimeProvider = ctx.Clock });

        board.SetAsOf(March1);

        Assert.All(board.State.Quotes, q => Assert.Null(q.Amount));
        Assert.NotNull(board.State.Context.DatedError);
    }

    [Fact]
    public void OldDateLoad_IgnoredAfterDateChange()
    {
        using var ctx = new BoardTestContext();
        Script(ctx, March1, 1.08, 0.86, 162, 0.95);
        var feb1 = new DateOnly(2024, 2, 1);
        Script(ctx, feb1, 1.05, 0.84, 158, 0.93);
        ctx.Historical.Hold = true;
        var board = ctx.CreateDated();
        board.SetAsOf(March1);

        ctx.Historical.Hold = false;
        board.SetAsOf(feb1);
        ctx.Historical.ReleaseAll();

        Assert.Equal(feb1, board.State.Context.AsOf);
        Assert.False(board.State.Context.IsLoadingDated);
        Assert.Equal(105, AmountOf(board.State, Usd)!.Value, Tolerance);
    }

    [Fact]
    public void DateClause_InInput_SetsAsOf_AndClauseRemovalClearsIt()
    {
        using var ctx = new BoardTestContext();
        Script(ctx, March1, 1.08, 0.86, 162, 0.95);
        var board = ctx.CreateDated();

        board.SetSourceText("200 on 2024-03-01");

        Assert.Equal(March1, board.State.Context.AsOf);
        Assert.Equal(200, board.State.Amount);
        Assert.Equal(216, AmountOf(board.State, Usd)!.Value, Tolerance);

        board.SetSourceText("200");

        Assert.Null(board.State.Context.AsOf);
        Assert.Equal(220, AmountOf(board.State, Usd)!.Value, Tolerance);
    }

    [Fact]
    public void InputWithoutClause_KeepsDateChosenBySetAsOf()
    {
        using var ctx = new BoardTestContext();
        Script(ctx, March1, 1.08, 0.86, 162, 0.95);
        var board = ctx.CreateDated();
        board.SetAsOf(March1);

        board.SetSourceText("50");

        Assert.Equal(March1, board.State.Context.AsOf);
        Assert.Equal(54, AmountOf(board.State, Usd)!.Value, Tolerance);
    }

    [Theory]
    [InlineData("100 on 2027-01-01", BoardInputError.DateInFuture, "Date is in the future")]
    [InlineData("100 on 1990-01-01", BoardInputError.DateTooOld, "No rates before Jan 4, 1999")]
    public void DateClause_Errors(string text, BoardInputError kind, string message)
    {
        using var ctx = new BoardTestContext();
        var board = ctx.CreateDated();

        board.SetSourceText(text);

        Assert.Equal(kind, board.State.ErrorKind);
        Assert.Equal(message, board.State.Error);
        Assert.Null(board.State.Amount);
    }
}
