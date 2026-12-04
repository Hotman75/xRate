using xRate.Core.Board;
using xRate.Core.Currencies;
using xRate.Core.Settings;
using xRate.Presentation.Board;
using xRate.Presentation.Tests.Board;
using xRate.Presentation.Tests.Fakes;
using xRate.Presentation.Text;
using xRate.Presentation.ViewModels;
using static xRate.Presentation.Tests.Board.BoardTestContext;
using static xRate.Presentation.Tests.Fakes.StubCurrencyCatalog;

namespace xRate.Presentation.Tests.ViewModels;

/// <summary>Session du sélecteur avec un vrai tableau (EUR source ; favorites USD, GBP, JPY, CHF).</summary>
public sealed class CurrencyPickerSessionTests : IDisposable
{
    private static readonly CurrencyCode Cad = CurrencyCode.Parse("CAD");

    private readonly BoardTestContext _ctx = new();
    private readonly FakeAnnouncer _announcer = new();
    private readonly CurrencyPickerViewModel _picker = new(new StubCurrencyCatalog(
    [
        Info("AUD", "Australian Dollar"),
        Info("CAD", "Canadian Dollar"),
        Info("CHF", "Swiss Franc"),
        Info("EUR", "Euro"),
        Info("GBP", "British Pound"),
        Info("JPY", "Japanese Yen"),
        Info("USD", "US Dollar"),
    ]));

    public void Dispose() => _ctx.Dispose();

    private CurrencyPickerSession Create(IBoardController board) => new(_picker, board, _announcer, EnglishAppTexts.Instance);

    private static string[] Results(CurrencyPickerViewModel picker) => picker.Results.Select(c => c.Code.Value).ToArray();

    private static CurrencyInfo Pick(CurrencyPickerViewModel picker, string code) => picker.Results.First(c => c.Code.Value == code);

    [Fact]
    public void OpenForSource_AllCurrencies_SearchReset()
    {
        var board = _ctx.Create();
        using var session = Create(board);
        _picker.SearchText = "dollar";

        session.OpenForSource();

        Assert.True(session.IsOpen);
        Assert.Equal(CurrencyPickerMode.ChangeSource, session.Mode);
        Assert.False(session.IsAddMode);
        Assert.Equal(string.Empty, _picker.SearchText);
        Assert.Equal(7, _picker.Results.Count);
    }

    [Fact]
    public void ChangeSource_Choose_SetsSourceAndCloses()
    {
        var board = _ctx.Create();
        using var session = Create(board);
        int closed = 0;
        session.Closed += (_, _) => closed++;
        session.OpenForSource();

        _picker.ChooseCommand.Execute(Pick(_picker, "CAD"));

        Assert.Equal(Cad, board.State.Source);
        Assert.False(session.IsOpen);
        Assert.Equal(1, closed);
    }

    [Fact]
    public void OpenForAdd_ExcludesSourceAndFavorites()
    {
        var board = _ctx.Create();
        using var session = Create(board);

        Assert.True(session.OpenForAdd());

        Assert.True(session.IsAddMode);
        Assert.Equal(["AUD", "CAD"], Results(_picker));
        Assert.False(session.HasMessage);
    }

    [Fact]
    public void AddMode_Choose_ShowsTemporaryAndCloses()
    {
        var board = _ctx.Create();
        using var session = Create(board);
        session.OpenForAdd();

        _picker.ChooseCommand.Execute(Pick(_picker, "CAD"));

        Assert.Equal(Cad, board.State.Quotes[0].Currency.Code);
        Assert.True(board.State.Quotes[0].IsTemporary);
        Assert.Equal(Cad, board.State.Selected);
        Assert.Equal(4, board.State.FavoriteCount);
        Assert.Equal(Eur, board.State.Source);
        Assert.False(session.IsOpen);
    }

    [Fact]
    public void AddMode_Star_AppendsFavoriteAndCloses()
    {
        var board = _ctx.Create();
        using var session = Create(board);
        session.OpenForAdd();
        Assert.True(_picker.ShowFavoriteAction);

        _picker.AddToFavoritesCommand.Execute(Pick(_picker, "CAD"));

        Assert.Equal(Cad, board.State.Quotes[^1].Currency.Code);
        Assert.False(board.State.Quotes[^1].IsTemporary);
        Assert.Equal(Eur, board.State.Source);
        Assert.False(session.IsOpen);
        Assert.False(_picker.ShowFavoriteAction);
    }

    [Fact]
    public void SourceMode_NoFavoriteAction()
    {
        var board = _ctx.Create();
        using var session = Create(board);
        session.OpenForAdd();
        session.Close();

        session.OpenForSource();

        Assert.False(_picker.ShowFavoriteAction);
    }

    [Fact]
    public void OpenForAdd_ExcludesTemporaries()
    {
        var board = _ctx.Create();
        using var session = Create(board);
        board.ShowTemporary(Cad);

        Assert.True(session.OpenForAdd());

        Assert.Equal(["AUD"], Results(_picker));
    }

    [Fact]
    public void AddMode_Choose_TemporaryLimit_StaysOpenWithMessage()
    {
        var board = new FakeBoardController(BoardStates.Default()) { ShowTemporaryResult = ShowCurrencyResult.LimitReached };
        using var session = Create(board);
        session.OpenForAdd();

        _picker.ChooseCommand.Execute(Pick(_picker, "CAD"));

        Assert.Contains("ShowTemporary:CAD", board.Calls);
        Assert.True(session.IsOpen);
        Assert.Equal("You can show up to 5 temporary currencies. Remove one or add it to favorites.", session.Message);
        Assert.Equal(session.Message, _announcer.Last);
    }

    [Theory]
    [InlineData(ShowCurrencyResult.AlreadyFavorite)]
    [InlineData(ShowCurrencyResult.AlreadyTemporary)]
    [InlineData(ShowCurrencyResult.IsSource)]
    public void AddMode_Choose_OtherResults_Close(ShowCurrencyResult result)
    {
        var board = new FakeBoardController(BoardStates.Default()) { ShowTemporaryResult = result };
        using var session = Create(board);
        session.OpenForAdd();

        _picker.ChooseCommand.Execute(Pick(_picker, "CAD"));

        Assert.False(session.IsOpen);
        Assert.DoesNotContain(board.Calls, c => c.StartsWith("AddFavorite", StringComparison.Ordinal));
    }

    [Fact]
    public void Close_RemovesExclusions()
    {
        var board = _ctx.Create();
        using var session = Create(board);
        session.OpenForAdd();

        session.Close();

        Assert.False(session.IsOpen);
        Assert.Empty(_picker.Excluded);
        Assert.Equal(7, _picker.Results.Count);
    }

    private static FavoriteQuote[] FullFavorites() => Enumerable.Range(0, AppPreferences.MaxFavorites)
        .Select(i => BoardStates.Quote(((char)('A' + i)).ToString() + "AA", 1, 1))
        .ToArray();

    [Fact]
    public void OpenForAdd_FavoritesFull_TemporaryStillPossible_NoMessage()
    {
        var board = new FakeBoardController(BoardStates.Default() with { Quotes = FullFavorites() });
        using var session = Create(board);

        Assert.True(session.IsFavoritesLimitReached);
        Assert.False(session.IsAddLimitReached);
        Assert.True(session.OpenForAdd());

        Assert.True(session.IsOpen);
        Assert.False(session.HasMessage);
    }

    [Fact]
    public void OpenForAdd_FavoritesAndTemporariesFull_MessageAnnounced()
    {
        var temporaries = Enumerable.Range(0, TemporaryList.MaxTemporaries)
            .Select(i => BoardStates.Quote("T" + ((char)('A' + i)).ToString() + "A", 1, 1) with { IsTemporary = true });
        var board = new FakeBoardController(BoardStates.Default() with { Quotes = [.. temporaries, .. FullFavorites()] });
        using var session = Create(board);

        Assert.True(session.IsAddLimitReached);
        Assert.False(session.OpenForAdd());

        Assert.True(session.IsOpen);
        Assert.Equal($"You can have up to {AppPreferences.MaxFavorites} favorites", session.Message);
        Assert.Equal(session.Message, _announcer.Last);
    }

    [Fact]
    public void Star_BoardRefusesLimit_StaysOpenWithMessage()
    {
        var board = new FakeBoardController(BoardStates.Default()) { AddFavoriteResult = AddFavoriteResult.LimitReached };
        using var session = Create(board);
        session.OpenForAdd();

        _picker.AddToFavoritesCommand.Execute(Pick(_picker, "CAD"));

        Assert.Contains("AddFavorite:CAD", board.Calls);
        Assert.True(session.IsOpen);
        Assert.Equal($"You can have up to {AppPreferences.MaxFavorites} favorites", session.Message);
        Assert.Equal(session.Message, _announcer.Last);
    }

    [Fact]
    public void ChooseWhileClosed_Ignored()
    {
        var board = new FakeBoardController(BoardStates.Default());
        using var session = Create(board);

        _picker.ChooseCommand.Execute(Pick(_picker, "CAD"));

        Assert.Empty(board.Calls);
    }

    [Fact]
    public void BoardChangedWhileAdding_ExclusionsFollow()
    {
        var board = _ctx.Create();
        using var session = Create(board);
        session.OpenForAdd();

        board.AddFavorite(CurrencyCode.Parse("AUD"));

        Assert.Equal(["CAD"], Results(_picker));
    }

    [Fact]
    public void TypingWhileAdding_ResultsNotRecreated()
    {
        var board = _ctx.Create();
        using var session = Create(board);
        session.OpenForAdd();
        var results = _picker.Results;

        board.SetSourceText("42");
        board.SetSourceText("420");

        Assert.Same(results, _picker.Results);
    }

    [Fact]
    public void OpenForSource_ComputesResultsOnce()
    {
        var board = _ctx.Create();
        using var session = Create(board);
        _picker.SearchText = "dollar";
        _picker.KindFilter = CurrencyKind.Fiat;
        int computed = 0;
        _picker.PropertyChanged += (_, e) =>
        {
            if (e.PropertyName == nameof(CurrencyPickerViewModel.Results)) computed++;
        };

        session.OpenForSource();

        Assert.Equal(1, computed);
        Assert.Equal(7, _picker.Results.Count);
    }

    [Fact]
    public void ChangeSource_CurrentSource_ClosesWithoutChange()
    {
        var board = new FakeBoardController(BoardStates.Default());
        using var session = Create(board);
        session.OpenForSource();

        _picker.ChooseCommand.Execute(Pick(_picker, board.State.Source.Value));

        Assert.DoesNotContain(board.Calls, c => c.StartsWith("SetSource", StringComparison.Ordinal));
        Assert.False(session.IsOpen);
    }

    [Fact]
    public void Dispose_StopsListening()
    {
        var board = new FakeBoardController(BoardStates.Default());
        var session = Create(board);
        session.OpenForSource();
        session.Dispose();

        _picker.ChooseCommand.Execute(Pick(_picker, "CAD"));

        Assert.Empty(board.Calls);
    }
}
