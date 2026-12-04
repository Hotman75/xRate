using xRate.Core.Settings;
using xRate.Presentation.Board;
using xRate.Presentation.Launch;
using xRate.Presentation.Tests.Board;
using xRate.Presentation.Tests.Fakes;
using static xRate.Presentation.Tests.Board.BoardTestContext;

namespace xRate.Presentation.Tests.Launch;

public sealed class PairNavigatorTests
{
    [Fact]
    public void NoPair_MainOnly_BoardUntouched()
    {
        var board = new FakeBoardController(BoardStates.Default());

        var result = PairNavigator.Open(board, ActivationRequest.None);

        Assert.Equal(PairNavigationResult.MainOnly, result);
        Assert.Empty(board.Calls);
    }

    [Fact]
    public void SamePair_MainOnly() =>
        Assert.Equal(PairNavigationResult.MainOnly,
            PairNavigator.Open(new FakeBoardController(BoardStates.Default()), new ActivationRequest("EUR", "eur")));

    [Fact]
    public void QuoteAlreadyFavorite_SelectsWithoutAdding()
    {
        var board = new FakeBoardController(BoardStates.Default());

        var result = PairNavigator.Open(board, new ActivationRequest("EUR", "GBP"));

        Assert.Equal(PairNavigationResult.Opened, result);
        Assert.Equal(["Select:GBP"], board.Calls);
    }

    [Fact]
    public void OtherSource_SetsSourceAddsAndSelects()
    {
        var board = new FakeBoardController(BoardStates.Default());

        var result = PairNavigator.Open(board, new ActivationRequest("CHF", "CAD"));

        Assert.Equal(PairNavigationResult.Opened, result);
        Assert.Equal(["SetSource:CHF", "AddFavorite:CAD", "Select:CAD"], board.Calls);
    }

    [Fact]
    public void FavoritesFull_SourceOnly()
    {
        var board = new FakeBoardController(BoardStates.Default()) { AddFavoriteResult = AddFavoriteResult.LimitReached };

        var result = PairNavigator.Open(board, new ActivationRequest("CHF", "CAD"));

        Assert.Equal(PairNavigationResult.OpenedWithoutFavorite, result);
        Assert.Equal(["SetSource:CHF", "AddFavorite:CAD"], board.Calls);
    }

    [Fact]
    public void AlreadyPresentResult_StillSelects()
    {
        var board = new FakeBoardController(BoardStates.Default()) { AddFavoriteResult = AddFavoriteResult.AlreadyPresent };

        Assert.Equal(PairNavigationResult.Opened, PairNavigator.Open(board, new ActivationRequest("EUR", "CAD")));
        Assert.Equal(["AddFavorite:CAD", "Select:CAD"], board.Calls);
    }

    [Fact]
    public void RealBoard_SourceChangedQuoteAddedAndSelected()
    {
        using var ctx = new BoardTestContext();
        var board = ctx.Create();

        var result = PairNavigator.Open(board, new ActivationRequest("USD", "GBP"));

        Assert.Equal(PairNavigationResult.Opened, result);
        Assert.Equal(Usd, board.State.Source);
        Assert.Equal(Gbp, board.State.Selected);
        Assert.Contains(board.State.Quotes, q => q.Currency.Code == Gbp);
    }
}
