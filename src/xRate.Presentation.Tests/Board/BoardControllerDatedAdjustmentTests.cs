using xRate.Presentation.Board;
using xRate.Core.Settings;
using xRate.Presentation.Tests.Fakes;
using static xRate.Presentation.Tests.Board.BoardTestContext;

namespace xRate.Presentation.Tests.Board;

/// <summary>Revue phase 7b : en mode daté, les taux personnalisés sont ignorés, les frais restent appliqués.</summary>
public class BoardControllerDatedAdjustmentTests
{
    private static readonly DateOnly March1 = new(2024, 3, 1);

    private static double? AmountOf(BoardState state, xRate.Core.Currencies.CurrencyCode code) =>
        state.Quotes.Single(q => q.Currency.Code == code).Amount;

    [Fact]
    public void Dated_IgnoresCustomRate_KeepsFee()
    {
        var p = DefaultPreferences();
        p.Fees = new FeePreferences { Enabled = true, Percent = 10, Preset = FeePreset.Custom };
        p.CustomRates = [new CustomRatePreference { Base = "USD", Quote = "EUR", Rate = 0.5 }];
        using var ctx = new BoardTestContext(p);
        ctx.Historical.Rates[FakeHistoricalRates.Key("EUR", "USD", March1)] = 1.08;
        ctx.Historical.Rates[FakeHistoricalRates.Key("EUR", "GBP", March1)] = 0.86;
        ctx.Historical.Rates[FakeHistoricalRates.Key("EUR", "JPY", March1)] = 162;
        ctx.Historical.Rates[FakeHistoricalRates.Key("EUR", "CHF", March1)] = 0.95;
        var board = ctx.CreateDated();

        // Taux courant : le taux personnalisé s'applique (1 / 0.5 = 2, sans frais).
        Assert.Equal(200, AmountOf(board.State, Usd)!.Value, Tolerance);

        board.SetAsOf(March1);

        // Daté : taux de marché daté × (1 − 10 %), le taux personnalisé est ignoré.
        Assert.Equal(108 * 0.9, AmountOf(board.State, Usd)!.Value, Tolerance);
        Assert.Equal(86 * 0.9, AmountOf(board.State, Gbp)!.Value, Tolerance);
        Assert.Equal(10, board.State.Context.FeePercent);

        board.SetAsOf(null);
        Assert.Equal(200, AmountOf(board.State, Usd)!.Value, Tolerance);
    }
}
