using xRate.Core.Currencies;
using xRate.Core.Settings;
using xRate.Presentation.Board;
using static xRate.Presentation.Tests.Board.BoardTestContext;

namespace xRate.Presentation.Tests.Board;

/// <summary>
/// Source changed in preferences.json by another process (Command Palette extension, default pair): the board follows
/// the new source and keeps every favorite, without writing anything back.
/// </summary>
public class BoardControllerExternalSourceTests
{
    private static readonly CurrencyCode Cad = CurrencyCode.Parse("CAD");

    private static IEnumerable<CurrencyCode> Codes(BoardState state) => state.Quotes.Select(q => q.Currency.Code);

    private static BoardTestContext NewContext()
    {
        var ctx = new BoardTestContext();
        ctx.Rates.RatesFromEur["CAD"] = 1.5;
        return ctx;
    }

    private static AppPreferences External(string source, List<string> favorites, string? selected = null) => new()
    {
        SourceCurrency = source,
        Favorites = favorites,
        SelectedFavorite = selected,
        LastAmountText = "100",
    };

    [Fact]
    public void SourceChanged_OldSourceBecameFavorite_NoFavoriteDropped_NothingWritten()
    {
        using var ctx = NewContext();
        var board = ctx.Create();
        int saves = ctx.Preferences.SaveCount;

        // Extension: GBP → JPY as default pair (GBP swapped with EUR, JPY moved first).
        ctx.Preferences.ReplaceExternally(External("GBP", ["JPY", "USD", "EUR", "CHF"], "USD"));

        Assert.Equal(Gbp, board.State.Source);
        Assert.Equal([Jpy, Usd, Eur, Chf], Codes(board.State));
        Assert.Equal(Usd, board.State.Selected);
        Assert.Equal(saves, ctx.Preferences.SaveCount);
    }

    [Fact]
    public void SourceChanged_SameFavorites_StillApplied()
    {
        using var ctx = NewContext();
        var board = ctx.Create();

        ctx.Preferences.ReplaceExternally(External("CAD", ["USD", "GBP", "JPY", "CHF"], "USD"));

        Assert.Equal(Cad, board.State.Source);
        Assert.Equal([Usd, Gbp, Jpy, Chf], Codes(board.State));
    }

    [Fact]
    public void SourceChanged_SelectedFavoriteBecameSource_SelectionFallsBack()
    {
        using var ctx = NewContext();
        var board = ctx.Create();
        Assert.Equal(Usd, board.State.Selected);

        ctx.Preferences.ReplaceExternally(External("USD", ["GBP", "EUR", "JPY", "CHF"], "EUR"));

        Assert.Equal(Usd, board.State.Source);
        Assert.Equal([Gbp, Eur, Jpy, Chf], Codes(board.State));
        Assert.Equal(Eur, board.State.Selected);
    }

    [Fact]
    public void SourceChanged_TemporaryBecameSource_OldSourceTakesItsPlace()
    {
        using var ctx = NewContext();
        var board = ctx.Create();
        Assert.Equal(ShowCurrencyResult.Shown, board.ShowTemporary(Cad));

        ctx.Preferences.ReplaceExternally(External("CAD", ["USD", "GBP", "JPY", "CHF"], "USD"));

        Assert.Equal(Cad, board.State.Source);
        // EUR, no longer the source nor a favorite, takes the place of the temporary CAD (as an in-app source change).
        Assert.Equal([Eur, Usd, Gbp, Jpy, Chf], Codes(board.State));
        Assert.True(board.State.Quotes[0].IsTemporary);
    }

    [Fact]
    public void SourceChanged_PinnedRowDropped_SourceDrivesAgain()
    {
        using var ctx = NewContext();
        var board = ctx.Create();
        Assert.True(board.SetRowText(Gbp, "50"));
        Assert.Equal(Gbp, board.State.Driver.PinnedRow);

        ctx.Preferences.ReplaceExternally(External("CHF", ["USD", "GBP", "JPY", "EUR"], "USD"));

        Assert.Equal(Chf, board.State.Source);
        Assert.Null(board.State.Driver.PinnedRow);
    }

    [Fact]
    public void SameSource_UnchangedFavorites_NoPublication()
    {
        using var ctx = NewContext();
        var board = ctx.Create();
        ctx.TakeCount();

        ctx.Preferences.ReplaceExternally(External("EUR", ["USD", "GBP", "JPY", "CHF"], "USD"));

        Assert.Equal(0, ctx.TakeCount());
    }
}
