using System.Globalization;
using xRate.Core.Board;
using xRate.Core.Helpers;
using xRate.Core.Settings;
using xRate.Presentation.Board;
using xRate.Presentation.Tests.Fakes;
using xRate.Presentation.Text;
using xRate.Presentation.ViewModels;
using static xRate.Presentation.Tests.Fakes.BoardStates;

namespace xRate.Presentation.Tests.ViewModels;

/// <summary>
/// Temporary rows of the favorites list (docs/v2/RETOURS-TESTS.md §1.3): counters, Move up / down index conversion,
/// close, star (promotion), limit notices, accessible names.
/// </summary>
public sealed class FavoritesTemporaryTests : IDisposable
{
    private readonly IDisposable _culture = UserCulture.Override(CultureInfo.GetCultureInfo("en-US"));
    private readonly FakeAnnouncer _announcer = new();
    private readonly FakeBoardController _board;
    private readonly CopyFeedbackViewModel _copy;
    private readonly FavoritesViewModel _vm;

    public FavoritesTemporaryTests()
    {
        _board = new FakeBoardController(WithTemporaries("USD"));
        var clock = new TimerTimeProvider(new DateTimeOffset(2026, 6, 15, 12, 0, 0, TimeSpan.Zero));
        _copy = new CopyFeedbackViewModel(new FakeClipboard(), EnglishAppTexts.Instance, new FakeAnnouncer(), new ImmediateDispatcher(), clock);
        _vm = new FavoritesViewModel(_board, _copy, _announcer, EnglishAppTexts.Instance);
        _vm.Apply(_board.State);
        _board.StateChanged += (_, _) => _vm.Apply(_board.State);
    }

    public void Dispose()
    {
        _vm.Dispose();
        _copy.Dispose();
        _culture.Dispose();
    }

    /// <summary>Temporary CAD (and <paramref name="more"/> temporaries before it), then favorites USD, GBP, JPY.</summary>
    private static BoardState WithTemporaries(string? selected, params string[] more)
    {
        var quotes = new List<FavoriteQuote>();
        foreach (var code in more) quotes.Add(Quote(code, 1, 1) with { IsTemporary = true });
        quotes.Add(Quote("CAD", 150, 1.5) with { IsTemporary = true });
        quotes.AddRange(Default().Quotes);
        return Default(selected) with { Quotes = quotes };
    }

    private FavoriteRowViewModel Row(string code) => _vm.Rows.Single(r => r.Code.Value == code);

    [Fact]
    public void Counters_FavoritesOnly_RowsIncludeTemporaries()
    {
        Assert.Equal(3, _vm.Count);
        Assert.Equal(4, _vm.RowCount);
        Assert.Equal(1, _vm.TemporaryCount);
        Assert.True(Row("CAD").IsTemporary);
        Assert.False(Row("USD").IsTemporary);
        Assert.Equal("CAD", _vm.Rows[0].Code.Value);
    }

    [Fact]
    public void MoveCommands_TemporaryNeverMoves_FirstFavoriteCannotGoUp()
    {
        Assert.False(Row("CAD").MoveUpCommand.CanExecute(null));
        Assert.False(Row("CAD").MoveDownCommand.CanExecute(null));
        Assert.False(Row("USD").MoveUpCommand.CanExecute(null));
        Assert.True(Row("USD").MoveDownCommand.CanExecute(null));
        Assert.False(Row("JPY").MoveDownCommand.CanExecute(null));

        Assert.False(_vm.MoveUp(Row("CAD")));
        Assert.False(_vm.MoveUp(Row("USD")));
        Assert.Empty(_board.Calls);
    }

    [Fact]
    public void Move_RowIndexConvertedToFavoriteIndex()
    {
        Row("GBP").MoveUpCommand.Execute(null);
        Row("GBP").MoveDownCommand.Execute(null);

        Assert.Equal(["MoveFavorite:1:0", "MoveFavorite:1:2"], _board.Calls);
    }

    [Fact]
    public void Remove_Temporary_ClosesIt_FavoriteRemoved()
    {
        Row("CAD").RemoveCommand.Execute(null);
        Row("USD").RemoveCommand.Execute(null);

        Assert.Equal(["RemoveTemporary:CAD", "RemoveFavorite:USD"], _board.Calls);
    }

    [Fact]
    public void RemoveSelected_Temporary_ClosesIt()
    {
        _board.Publish(WithTemporaries("CAD"));

        Assert.True(_vm.RemoveSelected());

        Assert.Equal(["RemoveTemporary:CAD"], _board.Calls);
    }

    [Fact]
    public void AddToFavorites_OnlyForTemporary_AnnouncesAdded()
    {
        Assert.True(Row("CAD").AddToFavoritesCommand.CanExecute(null));
        Assert.False(Row("USD").AddToFavoritesCommand.CanExecute(null));

        Row("CAD").AddToFavoritesCommand.Execute(null);

        Assert.Equal(["AddFavorite:CAD"], _board.Calls);
        Assert.Equal("CAD added to favorites", _announcer.Last);
        Assert.Null(_vm.NoticeText);
    }

    [Fact]
    public void AddToFavorites_FavoritesFull_NoticeShownAndAnnounced()
    {
        _board.AddFavoriteResult = AddFavoriteResult.LimitReached;

        Assert.Equal(AddFavoriteResult.LimitReached, _vm.AddToFavorites(Row("CAD")));

        Assert.Equal("You can have up to 12 favorites", _vm.NoticeText);
        Assert.True(_vm.HasNotice);
        Assert.Equal(_vm.NoticeText, _announcer.Last);
    }

    [Fact]
    public void TemporaryLimitReached_NoticeShownAnnouncedOnce_ThenCleared()
    {
        var limited = WithTemporaries("USD") with { TemporaryLimitReached = true };

        _board.Publish(limited);
        _board.Publish(limited with { SourceText = "1000" });

        string expected = "You can show up to 5 temporary currencies. Remove one or add it to favorites.";
        Assert.Equal(expected, _vm.NoticeText);
        Assert.Equal(1, _announcer.Messages.Count(m => m == expected));

        _board.Publish(WithTemporaries("USD"));
        Assert.Null(_vm.NoticeText);
    }

    [Fact]
    public void CanOpenPicker_FalseOnlyWhenFavoritesAndTemporariesFull()
    {
        string[] twelve = ["AAA", "BBB", "CCC", "DDD", "EEE", "FFF", "GGG", "HHH", "III", "JJJ", "KKK", "LLL"];
        var favorites = twelve.Select(c => Quote(c, 1, 1)).ToList();
        _board.Publish(Default() with { Quotes = favorites });
        Assert.False(_vm.CanAdd);
        Assert.True(_vm.CanOpenPicker);

        var temporaries = new[] { "TAA", "TBB", "TCC", "TDD", "TEE" }.Select(c => Quote(c, 1, 1) with { IsTemporary = true });
        _board.Publish(Default() with { Quotes = [.. temporaries, .. favorites] });
        Assert.False(_vm.CanOpenPicker);
    }

    [Fact]
    public void AccessibleTexts_OfTemporaryRow()
    {
        Assert.Equal("Add CAD to favorites", Row("CAD").AddToFavoritesName);
        Assert.Equal("Remove CAD from the list", Row("CAD").RemoveTemporaryName);
        Assert.Equal("not in favorites", Row("CAD").NotInFavoritesText);
        Assert.Equal(string.Empty, Row("USD").NotInFavoritesText);
    }

    [Fact]
    public void PromotedRow_SameInstance_NoLongerTemporary()
    {
        var cad = Row("CAD");
        var quotes = _board.State.Quotes;
        var promoted = quotes[0] with { IsTemporary = false };

        _board.Publish(_board.State with { Quotes = [quotes[1], quotes[2], quotes[3], promoted] });

        Assert.Same(cad, Row("CAD"));
        Assert.False(cad.IsTemporary);
        Assert.False(cad.AddToFavoritesCommand.CanExecute(null));
        Assert.Equal(4, _vm.Count);
        Assert.Equal(0, _vm.TemporaryCount);
    }
}
