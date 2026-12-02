using xRate.Core.Settings;
using xRate.Presentation.Board;
using static xRate.Presentation.Tests.Board.BoardTestContext;

namespace xRate.Presentation.Tests.Board;

/// <summary>Phase 7b §2.1 : frais et taux personnalisés sur les lignes, l'édition inverse et le contexte.</summary>
public class BoardControllerAdjustmentTests
{
    private static AppPreferences WithFee(double percent, params CustomRatePreference[] custom)
    {
        var p = DefaultPreferences();
        p.Fees = new FeePreferences { Enabled = percent != 0, Percent = percent, Preset = FeePreset.Custom };
        p.CustomRates = [.. custom];
        return p;
    }

    private static double? AmountOf(BoardState state, xRate.Core.Currencies.CurrencyCode code) =>
        state.Quotes.Single(q => q.Currency.Code == code).Amount;

    [Fact]
    public void NoAdjustment_ContextIsNone()
    {
        using var ctx = new BoardTestContext();
        var board = ctx.Create();

        Assert.Same(BoardRateContext.None, board.State.Context);
        Assert.Equal(110, AmountOf(board.State, Usd)!.Value, Tolerance);
    }

    [Fact]
    public void Fee_AppliesToRows_AndShowsInContext()
    {
        using var ctx = new BoardTestContext(WithFee(10));
        var board = ctx.Create();

        Assert.Equal(99, AmountOf(board.State, Usd)!.Value, Tolerance);
        Assert.Equal(76.5, AmountOf(board.State, Gbp)!.Value, Tolerance);
        Assert.Equal(10, board.State.Context.FeePercent);
        Assert.True(board.State.Context.IsVisible);
    }

    [Fact]
    public void Fee_AppliesToInverseRowEdit()
    {
        using var ctx = new BoardTestContext(WithFee(10));
        var board = ctx.Create();

        Assert.True(board.SetRowText(Usd, "99"));

        Assert.Equal(100, board.State.Amount!.Value, Tolerance);
        Assert.Equal(99, AmountOf(board.State, Usd)!.Value, Tolerance);
    }

    [Fact]
    public void CustomRate_ReplacesMarketRate_WithoutFee_AndInverseIsReciprocal()
    {
        using var ctx = new BoardTestContext(WithFee(10, new CustomRatePreference { Base = "USD", Quote = "EUR", Rate = 0.5 }));
        var board = ctx.Create();

        // EUR → USD = 1 / 0.5 = 2, sans frais ; GBP garde les frais.
        Assert.Equal(200, AmountOf(board.State, Usd)!.Value, Tolerance);
        Assert.Equal(76.5, AmountOf(board.State, Gbp)!.Value, Tolerance);

        Assert.True(board.SetRowText(Usd, "50"));
        Assert.Equal(25, board.State.Amount!.Value, Tolerance);
    }

    [Fact]
    public async Task FeeChangedExternally_RowsFollow()
    {
        using var ctx = new BoardTestContext();
        var board = ctx.Create();
        ctx.TakeCount();

        await ctx.Preferences.SaveAsync(WithFee(2.5), TestContext.Current.CancellationToken);

        Assert.Equal(107.25, AmountOf(board.State, Usd)!.Value, Tolerance);
        Assert.Equal(2.5, board.State.Context.FeePercent);
        Assert.Equal(1, ctx.TakeCount());
    }

    [Fact]
    public void Fee_RowRateIsTheAdjustedRate()
    {
        using var ctx = new BoardTestContext(WithFee(10));
        var board = ctx.Create();

        var usd = board.State.Quotes.Single(q => q.Currency.Code == Usd);
        Assert.Equal(0.99, usd.Rate!.Value, Tolerance);
    }

    [Fact]
    public void FeeAndCustomRate_MarketRateStaysTheMarket()
    {
        // Revue phase 7b : l'en-tête du graphe et l'éditeur d'alerte lisent MarketRate, jamais le taux ajusté.
        using var ctx = new BoardTestContext(WithFee(10, new CustomRatePreference { Base = "USD", Quote = "EUR", Rate = 0.5 }));
        var board = ctx.Create();

        var usd = board.State.Quotes.Single(q => q.Currency.Code == Usd);
        var gbp = board.State.Quotes.Single(q => q.Currency.Code == Gbp);
        Assert.Equal(2, usd.Rate!.Value, Tolerance);
        Assert.Equal(1.1, usd.MarketRate!.Value, Tolerance);
        Assert.Equal(0.765, gbp.Rate!.Value, Tolerance);
        Assert.Equal(0.85, gbp.MarketRate!.Value, Tolerance);

        Assert.True(board.SetRowText(Gbp, "10"));
        Assert.Equal(0.85, board.State.Quotes.Single(q => q.Currency.Code == Gbp).MarketRate!.Value, Tolerance);
    }
}
