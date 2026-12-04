using System.Globalization;
using xRate.Core.Settings;
using xRate.Presentation.Board;
using static xRate.Presentation.Tests.Board.BoardTestContext;

namespace xRate.Presentation.Tests.Board;

/// <summary>Épingle (saisie dans une ligne) : valeur exacte, survie au rafraîchissement, les 5 cas de chute.</summary>
public class BoardControllerPinTests
{
    /// <summary>Format aller-retour : le texte source relu redonne exactement le montant calculé.</summary>
    private static readonly BoardControllerOptions RoundTrip = new()
    {
        FormatAmount = v => v.ToString("R", CultureInfo.InvariantCulture),
    };

    private static double? AmountOf(BoardState state, xRate.Core.Currencies.CurrencyCode code) =>
        state.Quotes.Single(q => q.Currency.Code == code).Amount;

    [Fact]
    public void SetRowText_Valid_PinsRowWithExactAmount()
    {
        using var ctx = new BoardTestContext();
        var board = ctx.Create(RoundTrip);

        Assert.True(board.SetRowText(Usd, "123.45"));

        var state = board.State;
        Assert.Equal(AmountDriver.Row(Usd, 123.45), state.Driver);
        Assert.Equal(123.45, AmountOf(state, Usd));
        Assert.Equal(123.45 / 1.1, state.Amount!.Value, Tolerance);
        Assert.Equal(state.Amount.Value.ToString("R", CultureInfo.InvariantCulture), state.SourceText);
        Assert.Equal(123.45 / 1.1 * 0.85, AmountOf(state, Gbp)!.Value, Tolerance);
        Assert.Equal(Eur, state.Source);
    }

    [Fact]
    public void SetRowText_Expression_IsEvaluated()
    {
        using var ctx = new BoardTestContext();
        var board = ctx.Create(RoundTrip);

        Assert.True(board.SetRowText(Gbp, "(10+5)*2"));

        Assert.Equal(30, AmountOf(board.State, Gbp));
    }

    [Fact]
    public async Task RefreshAsync_Pinned_KeepsExactPinAndMovesSource()
    {
        using var ctx = new BoardTestContext();
        var board = ctx.Create(RoundTrip);
        board.SetRowText(Usd, "123.45");
        ctx.TakeCount();

        ctx.Rates.RatesFromEur["USD"] = 1.2;
        await board.RefreshAsync(TestContext.Current.CancellationToken);

        var state = board.State;
        Assert.Equal(1, ctx.Rates.RefreshCount);
        Assert.Equal(1, ctx.TakeCount());
        Assert.Equal(AmountDriver.Row(Usd, 123.45), state.Driver);
        Assert.Equal(123.45, AmountOf(state, Usd));
        Assert.Equal(123.45 / 1.2, state.Amount!.Value, Tolerance);
        Assert.Equal(123.45 / 1.2 * 0.85, AmountOf(state, Gbp)!.Value, Tolerance);
    }

    [Fact]
    public async Task RefreshAsync_PinnedRateBecomesUnknown_SourceTakesOverWithLastAmount()
    {
        using var ctx = new BoardTestContext();
        var board = ctx.Create(RoundTrip);
        board.SetRowText(Usd, "110");
        double sourceAmount = board.State.Amount!.Value;

        ctx.Rates.RatesFromEur.Remove("USD");
        await board.RefreshAsync(TestContext.Current.CancellationToken);

        Assert.True(board.State.Driver.IsSource);
        Assert.Equal(sourceAmount, board.State.Amount);
        Assert.Null(AmountOf(board.State, Usd));
    }

    [Fact]
    public void PinFalls_WhenSourceTextIsTyped()
    {
        using var ctx = new BoardTestContext();
        var board = ctx.Create(RoundTrip);
        board.SetRowText(Usd, "123.45");

        board.SetSourceText("50");

        Assert.True(board.State.Driver.IsSource);
        Assert.Equal(50, board.State.Amount);
        Assert.Equal(55, AmountOf(board.State, Usd)!.Value, Tolerance);
    }

    [Fact]
    public void PinFalls_WhenSourceTextIsRetypedIdentical()
    {
        using var ctx = new BoardTestContext();
        var board = ctx.Create(RoundTrip);
        board.SetRowText(Usd, "123.45");

        board.SetSourceText(board.State.SourceText);

        Assert.True(board.State.Driver.IsSource);
    }

    [Fact]
    public void PinFalls_WhenSourceChanges()
    {
        using var ctx = new BoardTestContext();
        var board = ctx.Create(RoundTrip);
        board.SetRowText(Usd, "110");
        string text = board.State.SourceText;

        board.SetSource(Jpy);

        var state = board.State;
        Assert.True(state.Driver.IsSource);
        Assert.Equal(Jpy, state.Source);
        Assert.Equal(text, state.SourceText);
        // Montant relu depuis le texte affiché, par le même évaluateur que le contrôleur.
        double expected = AmountInputEvaluator.EvaluateSource(text, CultureInfo.InvariantCulture).Amount!.Value;
        Assert.Equal(expected, state.Amount!.Value, Tolerance);
    }

    [Fact]
    public void PinFalls_OnSwap()
    {
        using var ctx = new BoardTestContext();
        var board = ctx.Create(RoundTrip);
        board.SetRowText(Gbp, "85");

        board.Swap();

        Assert.True(board.State.Driver.IsSource);
        Assert.Equal(Usd, board.State.Source);
    }

    [Fact]
    public void PinMoves_WhenAnotherRowIsEdited()
    {
        using var ctx = new BoardTestContext();
        var board = ctx.Create(RoundTrip);
        board.SetRowText(Usd, "123.45");

        Assert.True(board.SetRowText(Gbp, "10"));

        Assert.Equal(AmountDriver.Row(Gbp, 10), board.State.Driver);
        Assert.Equal(10, AmountOf(board.State, Gbp));
        Assert.Equal(10 / 0.85 * 1.1, AmountOf(board.State, Usd)!.Value, Tolerance);
    }

    [Fact]
    public void PinFalls_WhenPinnedFavoriteIsRemoved()
    {
        using var ctx = new BoardTestContext();
        var board = ctx.Create(RoundTrip);
        board.SetRowText(Usd, "123.45");
        double sourceAmount = board.State.Amount!.Value;
        ctx.TakeCount();

        var p = DefaultPreferences();
        p.Favorites = ["GBP", "JPY", "CHF"];
        ctx.Preferences.ReplaceExternally(p);

        var state = board.State;
        Assert.Equal(1, ctx.TakeCount());
        Assert.True(state.Driver.IsSource);
        Assert.DoesNotContain(state.Quotes, q => q.Currency.Code == Usd);
        Assert.Equal(sourceAmount, state.Amount);
        Assert.Equal(Gbp, state.Selected);
    }

    [Fact]
    public void PinSurvives_WhenAnotherFavoriteIsRemoved()
    {
        using var ctx = new BoardTestContext();
        var board = ctx.Create(RoundTrip);
        board.SetRowText(Usd, "123.45");

        var p = DefaultPreferences();
        p.Favorites = ["USD", "JPY"];
        ctx.Preferences.ReplaceExternally(p);

        Assert.Equal(AmountDriver.Row(Usd, 123.45), board.State.Driver);
        Assert.Equal(2, board.State.Quotes.Count);
        Assert.Equal(123.45, AmountOf(board.State, Usd));
    }

    [Fact]
    public async Task Pin_IsNotPersisted_LastAmountTextGetsFormattedSource()
    {
        using var ctx = new BoardTestContext();
        var board = ctx.Create(new BoardControllerOptions { FormatAmount = v => v.ToString("0.00", CultureInfo.InvariantCulture) });

        board.SetRowText(Usd, "110");
        await ctx.Updater.FlushAsync();

        AppPreferences saved = ctx.Preferences.Current;
        Assert.Equal("100.00", saved.LastAmountText);
        Assert.Equal("EUR", saved.SourceCurrency);
        Assert.Equal("100.00", board.State.SourceText);
    }
}
