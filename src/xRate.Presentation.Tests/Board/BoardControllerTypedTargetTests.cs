using xRate.Core.Currencies;
using xRate.Core.Settings;
using xRate.Presentation.Board;
using static xRate.Presentation.Tests.Board.BoardTestContext;

namespace xRate.Presentation.Tests.Board;

/// <summary>
/// Target typed in the source text (docs/v2/RETOURS-TESTS.md §1.3 "Saisie", D3, D4): selects its row or shows a
/// provisional temporary currency, one per input even keystroke by keystroke.
/// </summary>
public class BoardControllerTypedTargetTests
{
    private static readonly CurrencyCode Cad = CurrencyCode.Parse("CAD");
    private static readonly CurrencyCode Usdt = CurrencyCode.Parse("USDT");

    /// <summary>EUR source, favorites GBP and JPY (USD and CAD are not favorites), « 100 ».</summary>
    private static BoardTestContext NewContext(string lastAmountText = "100")
    {
        var ctx = new BoardTestContext(new AppPreferences
        {
            SourceCurrency = "EUR",
            Favorites = ["GBP", "JPY"],
            SelectedFavorite = "GBP",
            LastAmountText = lastAmountText,
        });
        ctx.Rates.RatesFromEur["CAD"] = 1.5;
        ctx.Rates.RatesFromEur["USDT"] = 1.1;
        return ctx;
    }

    private static CurrencyCode[] Temporaries(BoardState state) =>
        state.Quotes.Where(q => q.IsTemporary).Select(q => q.Currency.Code).ToArray();

    private static void TypeByKeystroke(BoardController board, string text)
    {
        for (int i = 1; i <= text.Length; i++) board.SetSourceText(text[..i]);
    }

    [Theory]
    [InlineData("150 eur usd")]
    [InlineData("150eur $")]
    public void SimpleInputWithTarget_ShowsTemporary_SourceUnchanged(string text)
    {
        using var ctx = NewContext();
        var board = ctx.Create();

        board.SetSourceText(text);

        Assert.Equal(Eur, board.State.Source);
        Assert.Equal(150, board.State.Amount!.Value, Tolerance);
        Assert.Equal([Usd], Temporaries(board.State));
        Assert.Equal(Usd, board.State.Selected);
        Assert.Equal(165, board.State.Quotes[0].Amount!.Value, Tolerance);
        Assert.Equal(1, ctx.TakeCount());
    }

    [Fact]
    public void SourceAndFavoriteTarget_SourceChanges_TargetSelected()
    {
        using var ctx = NewContext();
        var board = ctx.Create();

        board.SetSourceText("100 usd to jpy");

        Assert.Equal(Usd, board.State.Source);
        Assert.Equal(Jpy, board.State.Selected);
        Assert.Empty(Temporaries(board.State));
    }

    [Fact]
    public void SourceAndNewTarget_SourceChanges_TemporaryShown()
    {
        using var ctx = NewContext();
        var board = ctx.Create();

        board.SetSourceText("100 gbp to cad");

        Assert.Equal(Gbp, board.State.Source);
        Assert.Equal([Cad], Temporaries(board.State));
        Assert.Equal(Cad, board.State.Selected);
    }

    [Fact]
    public void FavoriteTarget_SelectedWithoutTemporary()
    {
        using var ctx = NewContext();
        var board = ctx.Create();

        board.SetSourceText("150 eur jpy");

        Assert.Equal(Jpy, board.State.Selected);
        Assert.Empty(Temporaries(board.State));
    }

    [Fact]
    public void KeystrokeByKeystroke_OneTemporary()
    {
        using var ctx = NewContext();
        var board = ctx.Create();

        TypeByKeystroke(board, "150 eur usd");

        Assert.Equal(Eur, board.State.Source);
        Assert.Equal([Usd], Temporaries(board.State));
        Assert.Equal(Usd, board.State.Selected);
    }

    [Fact]
    public void KeystrokeByKeystroke_UsdThenUsdt_ReplacesProvisional()
    {
        using var ctx = NewContext();
        var board = ctx.Create();

        TypeByKeystroke(board, "150 eur usdt");

        Assert.Equal([Usdt], Temporaries(board.State));
        Assert.Equal(Usdt, board.State.Selected);
    }

    [Fact]
    public void ConfirmedTemporary_NotReplacedByNextTarget()
    {
        using var ctx = NewContext();
        var board = ctx.Create();
        board.SetSourceText("150 eur usd");
        board.SetSourceText("200 eur usd"); // no longer extends "150 eur usd": USD confirmed

        board.SetSourceText("200 eur cad");

        Assert.Equal([Cad, Usd], Temporaries(board.State));
    }

    // Review: a provisional temporary adopted by the user (D4) is confirmed and no longer replaced by typing.

    [Fact]
    public void ProvisionalSelectedByUser_NotReplacedByNextTarget()
    {
        using var ctx = NewContext();
        var board = ctx.Create();
        board.SetSourceText("150 eur usd");
        board.Select(Gbp);
        board.Select(Usd); // clicked back by the user: adopted

        board.SetSourceText("150 eur usdt");

        Assert.Equal([Usdt, Usd], Temporaries(board.State));
    }

    [Fact]
    public void ProvisionalAmountEdited_NotReplacedByNextTarget()
    {
        using var ctx = NewContext();
        var board = ctx.Create();
        board.SetSourceText("150 eur usd");
        Assert.True(board.SetRowText(Usd, "200"));

        board.SetSourceText("150 eur usdt");

        Assert.Equal([Usdt, Usd], Temporaries(board.State));
    }

    [Fact]
    public void ProvisionalShownAgain_NotReplacedByNextTarget()
    {
        using var ctx = NewContext();
        var board = ctx.Create();
        board.SetSourceText("150 eur usd");
        Assert.Equal(ShowCurrencyResult.AlreadyTemporary, board.ShowTemporary(Usd));

        board.SetSourceText("150 eur usdt");

        Assert.Equal([Usdt, Usd], Temporaries(board.State));
    }

    [Fact]
    public void SameTargetAgain_NoDuplicate_NoReselection()
    {
        using var ctx = NewContext();
        var board = ctx.Create();
        board.SetSourceText("150 eur usd");
        board.Select(Gbp);

        board.SetSourceText("150 eur usd ");
        board.SetSourceText("1500 eur usd");

        Assert.Equal([Usd], Temporaries(board.State));
        Assert.Equal(Gbp, board.State.Selected);
        Assert.Equal(1500, board.State.Amount!.Value, Tolerance);
    }

    [Fact]
    public void ClosedTemporary_DoesNotReappearWhenAmountChanges()
    {
        using var ctx = NewContext();
        var board = ctx.Create();
        board.SetSourceText("150 eur usd");
        board.RemoveTemporary(Usd);

        board.SetSourceText("200 eur usd");

        Assert.Empty(Temporaries(board.State));
        Assert.Equal(Gbp, board.State.Selected);
    }

    [Fact]
    public void Startup_RememberedTarget_NoTemporary_NotCreatedLater()
    {
        using var ctx = NewContext(lastAmountText: "150 eur usd");
        var board = ctx.Create();

        Assert.Empty(Temporaries(board.State));
        Assert.Equal(Gbp, board.State.Selected);

        board.SetSourceText("200 eur usd");

        Assert.Empty(Temporaries(board.State));
    }

    [Fact]
    public void LimitReached_FlagSet_ThenClearedWhenATemporaryLeaves()
    {
        using var ctx = NewContext();
        var board = ctx.Create();
        foreach (var code in new[] { "AUD", "NZD", "SEK", "NOK", "DKK" }) board.ShowTemporary(CurrencyCode.Parse(code));
        ctx.TakeCount();

        board.SetSourceText("150 eur usd");

        Assert.True(board.State.TemporaryLimitReached);
        Assert.DoesNotContain(Usd, Temporaries(board.State));
        Assert.Equal(1, ctx.TakeCount());

        board.SetSourceText("1500 eur usd");
        Assert.True(board.State.TemporaryLimitReached);

        board.RemoveTemporary(CurrencyCode.Parse("AUD"));
        Assert.False(board.State.TemporaryLimitReached);
    }

    [Fact]
    public void LimitReached_ProvisionalReplacementStillPossible()
    {
        using var ctx = NewContext();
        var board = ctx.Create();
        foreach (var code in new[] { "AUD", "NZD", "SEK", "NOK" }) board.ShowTemporary(CurrencyCode.Parse(code));

        TypeByKeystroke(board, "150 eur usdt");

        Assert.False(board.State.TemporaryLimitReached);
        Assert.Equal(Usdt, Temporaries(board.State)[0]);
        Assert.Equal(TemporaryList.MaxTemporaries, board.State.TemporaryCount);
    }

    [Fact]
    public void MultiCurrencyQuery_NewTarget_ShowsTemporary_SourceUnchanged()
    {
        using var ctx = NewContext();
        var board = ctx.Create();

        board.SetSourceText("100 usd + 50 gbp to cad");

        Assert.Equal(Eur, board.State.Source);
        Assert.Equal([Cad], Temporaries(board.State));
        Assert.Equal(Cad, board.State.Selected);
        Assert.Equal(Cad, board.State.Query!.Target);
    }

    [Fact]
    public void TargetIsSource_NothingShown()
    {
        using var ctx = NewContext();
        var board = ctx.Create();

        board.SetSourceText("100 usd + 50 gbp to eur");

        Assert.Empty(Temporaries(board.State));
        Assert.Equal(Gbp, board.State.Selected);
    }

    [Fact]
    public void AmountWithoutCurrencyToTarget_KeepsV1Behavior()
    {
        using var ctx = NewContext();
        var board = ctx.Create();
        var expected = AmountInputEvaluator.EvaluateBoard("100 to cad", System.Globalization.CultureInfo.InvariantCulture, new DateOnly(2026, 11, 30));

        board.SetSourceText("100 to cad");

        Assert.Null(expected.Target);
        Assert.Empty(Temporaries(board.State));
    }

    [Fact]
    public void TypedTemporaryBecomesSource_OldSourceTakesItsPlace()
    {
        using var ctx = NewContext();
        var board = ctx.Create();
        board.SetSourceText("150 eur usd");

        board.SetSourceText("150 usd");

        Assert.Equal(Usd, board.State.Source);
        Assert.Equal([Eur], Temporaries(board.State));
        Assert.Equal(Eur, board.State.Selected);
    }
}
