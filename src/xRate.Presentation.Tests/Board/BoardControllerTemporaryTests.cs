using xRate.Core.Currencies;
using xRate.Core.History;
using xRate.Core.Settings;
using xRate.Presentation.Board;
using static xRate.Presentation.Tests.Board.BoardTestContext;

namespace xRate.Presentation.Tests.Board;

/// <summary>Temporary currencies of the board (docs/v2/RETOURS-TESTS.md §1.3): show, close, promote, D9, sync.</summary>
public class BoardControllerTemporaryTests
{
    private static readonly CurrencyCode Cad = CurrencyCode.Parse("CAD");
    private static readonly CurrencyCode Aud = CurrencyCode.Parse("AUD");

    private static IEnumerable<CurrencyCode> Codes(BoardState state) => state.Quotes.Select(q => q.Currency.Code);

    private static IEnumerable<CurrencyCode> Temporaries(BoardState state) =>
        state.Quotes.Where(q => q.IsTemporary).Select(q => q.Currency.Code);

    private static BoardTestContext NewContext()
    {
        var ctx = new BoardTestContext();
        ctx.Rates.RatesFromEur["CAD"] = 1.5;
        ctx.Rates.RatesFromEur["AUD"] = 1.6;
        return ctx;
    }

    // ---- ShowTemporary ----

    [Fact]
    public async Task ShowTemporary_AddsAtHeadSelected_OnePublication_NeverPersisted()
    {
        using var ctx = NewContext();
        var board = ctx.Create();

        Assert.Equal(ShowCurrencyResult.Shown, board.ShowTemporary(Cad));

        Assert.Equal([Cad, Usd, Gbp, Jpy, Chf], Codes(board.State));
        Assert.True(board.State.Quotes[0].IsTemporary);
        Assert.All(board.State.Quotes.Skip(1), q => Assert.False(q.IsTemporary));
        Assert.Equal(Cad, board.State.Selected);
        Assert.Equal(1, board.State.TemporaryCount);
        Assert.Equal(4, board.State.FavoriteCount);
        Assert.Equal(150, board.State.Quotes[0].Amount!.Value, Tolerance);
        Assert.Equal(1, ctx.TakeCount());

        await ctx.Updater.FlushAsync();
        Assert.Equal(["USD", "GBP", "JPY", "CHF"], ctx.Preferences.Current.Favorites);
        Assert.Equal("USD", ctx.Preferences.Current.SelectedFavorite);
    }

    [Fact]
    public void ShowTemporary_MostRecentFirst()
    {
        using var ctx = NewContext();
        var board = ctx.Create();

        board.ShowTemporary(Cad);
        board.ShowTemporary(Aud);

        Assert.Equal([Aud, Cad], Temporaries(board.State));
        Assert.Equal(Aud, board.State.Selected);
    }

    [Fact]
    public void ShowTemporary_Favorite_SelectsWithoutAdding()
    {
        using var ctx = NewContext();
        var board = ctx.Create();

        Assert.Equal(ShowCurrencyResult.AlreadyFavorite, board.ShowTemporary(Gbp));

        Assert.Empty(Temporaries(board.State));
        Assert.Equal(Gbp, board.State.Selected);
    }

    [Fact]
    public void ShowTemporary_AlreadyTemporary_SelectsWithoutDuplicate()
    {
        using var ctx = NewContext();
        var board = ctx.Create();
        board.ShowTemporary(Cad);
        board.Select(Usd);

        Assert.Equal(ShowCurrencyResult.AlreadyTemporary, board.ShowTemporary(Cad));

        Assert.Equal([Cad], Temporaries(board.State));
        Assert.Equal(Cad, board.State.Selected);
    }

    [Fact]
    public void ShowTemporary_Source_NoChange()
    {
        using var ctx = NewContext();
        var board = ctx.Create();

        Assert.Equal(ShowCurrencyResult.IsSource, board.ShowTemporary(Eur));

        Assert.Equal(0, ctx.TakeCount());
        Assert.Empty(Temporaries(board.State));
    }

    [Fact]
    public void ShowTemporary_LimitReached_NoChange()
    {
        using var ctx = NewContext();
        var board = ctx.Create();
        foreach (var code in new[] { "CAD", "AUD", "NZD", "SEK", "NOK" }) board.ShowTemporary(CurrencyCode.Parse(code));
        ctx.TakeCount();
        var before = board.State;

        Assert.Equal(ShowCurrencyResult.LimitReached, board.ShowTemporary(CurrencyCode.Parse("DKK")));

        Assert.Same(before, board.State);
        Assert.Equal(0, ctx.TakeCount());
        Assert.Equal(TemporaryList.MaxTemporaries, board.State.TemporaryCount);
    }

    [Fact]
    public void ShowTemporary_AfterDispose_InvalidCode()
    {
        using var ctx = NewContext();
        var board = ctx.Create();
        board.Dispose();

        Assert.Equal(ShowCurrencyResult.InvalidCode, board.ShowTemporary(Cad));
    }

    [Fact]
    public void ShowTemporary_LoadsSparklineOfTheTemporary()
    {
        using var ctx = NewContext();
        ctx.History.Sparklines["CAD"] = Series(Eur, Cad, 1.4, 1.45, 1.5);
        var board = ctx.Create();
        int before = ctx.History.SparklineRequests;

        board.ShowTemporary(Cad);

        Assert.Equal(before + 1, ctx.History.SparklineRequests);
        Assert.NotNull(board.State.Quotes[0].Sparkline);
        Assert.NotNull(board.State.Quotes[0].ChangePercent7d);
    }

    // ---- RemoveTemporary ----

    [Fact]
    public void RemoveTemporary_Selected_BackToLastFavorite()
    {
        using var ctx = NewContext();
        var board = ctx.Create();
        board.Select(Gbp);
        board.ShowTemporary(Cad);
        ctx.TakeCount();

        Assert.True(board.RemoveTemporary(Cad));

        Assert.Empty(Temporaries(board.State));
        Assert.Equal(Gbp, board.State.Selected);
        Assert.Equal(1, ctx.TakeCount());
    }

    [Fact]
    public void RemoveTemporary_NotSelected_SelectionKept()
    {
        using var ctx = NewContext();
        var board = ctx.Create();
        board.ShowTemporary(Cad);
        board.Select(Jpy);

        Assert.True(board.RemoveTemporary(Cad));

        Assert.Equal(Jpy, board.State.Selected);
    }

    [Fact]
    public void RemoveTemporary_NoFavorite_FirstRow()
    {
        using var ctx = new BoardTestContext(new AppPreferences { SourceCurrency = "EUR", Favorites = [], LastAmountText = "100" });
        ctx.Rates.RatesFromEur["CAD"] = 1.5;
        ctx.Rates.RatesFromEur["AUD"] = 1.6;
        var board = ctx.Create();
        board.ShowTemporary(Cad);
        board.ShowTemporary(Aud);

        Assert.True(board.RemoveTemporary(Aud));

        Assert.Equal(Cad, board.State.Selected);
    }

    [Fact]
    public void RemoveTemporary_Absent_False()
    {
        using var ctx = NewContext();
        var board = ctx.Create();

        Assert.False(board.RemoveTemporary(Gbp));
        Assert.Equal(0, ctx.TakeCount());
    }

    [Fact]
    public void RemoveTemporary_Pinned_PinDrops()
    {
        using var ctx = NewContext();
        var board = ctx.Create();
        board.ShowTemporary(Cad);
        Assert.True(board.SetRowText(Cad, "300"));
        Assert.Equal(Cad, board.State.Driver.PinnedRow);
        Assert.Equal(200, board.State.Amount!.Value, Tolerance);

        board.RemoveTemporary(Cad);

        Assert.Null(board.State.Driver.PinnedRow);
        Assert.Equal(200, board.State.Amount!.Value, Tolerance);
    }

    // ---- Promotion ----

    [Fact]
    public async Task AddFavorite_Temporary_Promoted_SelectionKept_Persisted()
    {
        using var ctx = NewContext();
        var board = ctx.Create();
        board.ShowTemporary(Cad);
        ctx.TakeCount();

        Assert.Equal(AddFavoriteResult.Added, board.AddFavorite(Cad));

        Assert.Equal([Usd, Gbp, Jpy, Chf, Cad], Codes(board.State));
        Assert.All(board.State.Quotes, q => Assert.False(q.IsTemporary));
        Assert.Equal(Cad, board.State.Selected);
        Assert.Equal(1, ctx.TakeCount());

        await ctx.Updater.FlushAsync();
        Assert.Equal(["USD", "GBP", "JPY", "CHF", "CAD"], ctx.Preferences.Current.Favorites);
        Assert.Equal("CAD", ctx.Preferences.Current.SelectedFavorite);
    }

    [Fact]
    public void AddFavorite_TemporaryNotSelected_SelectionUnchanged()
    {
        using var ctx = NewContext();
        var board = ctx.Create();
        board.ShowTemporary(Cad);
        board.Select(Gbp);

        board.AddFavorite(Cad);

        Assert.Equal(Gbp, board.State.Selected);
    }

    [Fact]
    public void AddFavorite_Temporary_FavoritesFull_StaysTemporary()
    {
        string[] twelve = ["USD", "GBP", "JPY", "CHF", "SEK", "NOK", "DKK", "PLN", "CZK", "HUF", "NZD", "SGD"];
        using var ctx = new BoardTestContext(new AppPreferences { SourceCurrency = "EUR", Favorites = [.. twelve], LastAmountText = "100" });
        var board = ctx.Create();
        board.ShowTemporary(Cad);

        Assert.Equal(AddFavoriteResult.LimitReached, board.AddFavorite(Cad));

        Assert.Equal([Cad], Temporaries(board.State));
    }

    [Fact]
    public async Task AddFavorite_Temporary_RefusedByFile_BackAsTemporary_SelectionKept()
    {
        using var ctx = NewContext();
        var board = ctx.Create();
        ctx.Preferences.RaiseChangedOnSave = false;
        board.ShowTemporary(Aud);
        board.ShowTemporary(Cad);
        Assert.Equal(AddFavoriteResult.Added, board.AddFavorite(Cad));
        Assert.Equal([Aud], Temporaries(board.State));

        // Favorites filled meanwhile by the extension (Changed not received yet): the add is refused by the file.
        List<string> full = ["USD", "GBP", "JPY", "CHF", "SEK", "NOK", "DKK", "PLN", "CZK", "HUF", "NZD", "SGD"];
        ctx.Preferences.ReplaceSilently(new AppPreferences { SourceCurrency = "EUR", Favorites = [.. full], SelectedFavorite = "USD", LastAmountText = "100" });
        await ctx.Updater.FlushAsync();

        Assert.Equal(full, ctx.Preferences.Current.Favorites);
        Assert.Equal([Cad, Aud], Temporaries(board.State));
        Assert.Equal(Cad, board.State.Selected);
    }

    [Fact]
    public async Task AddFavorite_Temporary_WriteFails_BackAsTemporary()
    {
        using var ctx = NewContext();
        var board = ctx.Create();
        ctx.Preferences.SaveFailure = new IOException("locked");
        board.ShowTemporary(Cad);
        Assert.Equal(AddFavoriteResult.Added, board.AddFavorite(Cad));

        await ctx.Updater.FlushAsync();

        Assert.Equal(["USD", "GBP", "JPY", "CHF"], ctx.Preferences.Current.Favorites);
        Assert.Equal([Cad, Usd, Gbp, Jpy, Chf], Codes(board.State));
        Assert.Equal([Cad], Temporaries(board.State));
        Assert.Equal(Cad, board.State.Selected);
    }

    [Fact]
    public async Task AddFavorite_Temporary_Persisted_ThenRemovedElsewhere_NotBackAsTemporary()
    {
        using var ctx = NewContext();
        var board = ctx.Create();
        board.ShowTemporary(Cad);
        Assert.Equal(AddFavoriteResult.Added, board.AddFavorite(Cad));
        await ctx.Updater.FlushAsync();

        // Removed later by the extension: an ordinary favorite removal, not a refused promotion.
        ctx.Preferences.ReplaceExternally(new AppPreferences { SourceCurrency = "EUR", Favorites = ["USD", "GBP", "JPY", "CHF"], LastAmountText = "100" });

        Assert.Empty(Temporaries(board.State));
        Assert.Equal([Usd, Gbp, Jpy, Chf], Codes(board.State));
    }

    // ---- Selection, row edit ----

    [Fact]
    public async Task Select_Temporary_NotPersisted()
    {
        using var ctx = NewContext();
        var board = ctx.Create();
        board.ShowTemporary(Cad);
        board.Select(Gbp);

        board.Select(Cad);

        Assert.Equal(Cad, board.State.Selected);
        await ctx.Updater.FlushAsync();
        Assert.Equal("GBP", ctx.Preferences.Current.SelectedFavorite);
    }

    [Fact]
    public void SetRowText_Temporary_PinsAndRecalculates()
    {
        using var ctx = NewContext();
        var board = ctx.Create();
        board.ShowTemporary(Cad);

        Assert.True(board.SetRowText(Cad, "300"));

        Assert.Equal(200, board.State.Amount!.Value, Tolerance);
        Assert.Equal(300, board.State.Quotes[0].Amount!.Value, Tolerance);
        Assert.True(board.State.Quotes[0].IsTemporary);
        Assert.Equal(220, board.State.Quotes.Single(q => q.Currency.Code == Usd).Amount!.Value, Tolerance);
    }

    [Fact]
    public void MoveFavorite_IndexesAreFavoriteIndexes()
    {
        using var ctx = NewContext();
        var board = ctx.Create();
        board.ShowTemporary(Cad);

        Assert.True(board.MoveFavorite(0, 1));

        Assert.Equal([Cad, Gbp, Usd, Jpy, Chf], Codes(board.State));
    }

    // ---- Source change (D9) ----

    [Fact]
    public async Task Swap_SelectedTemporary_OldSourceTakesItsPlace()
    {
        using var ctx = NewContext();
        var board = ctx.Create();
        board.ShowTemporary(Aud);
        board.ShowTemporary(Cad);
        board.Select(Aud);

        board.Swap();

        Assert.Equal(Aud, board.State.Source);
        Assert.Equal([Cad, Eur], Temporaries(board.State));
        Assert.Equal(Eur, board.State.Selected);
        await ctx.Updater.FlushAsync();
        Assert.Equal(["USD", "GBP", "JPY", "CHF"], ctx.Preferences.Current.Favorites);
        Assert.Equal("AUD", ctx.Preferences.Current.SourceCurrency);
    }

    [Fact]
    public void SetSource_Favorite_SelectedTemporaryStaysSelected()
    {
        using var ctx = NewContext();
        var board = ctx.Create();
        board.ShowTemporary(Cad);

        board.SetSource(Gbp);

        Assert.Equal(Gbp, board.State.Source);
        Assert.Equal([Cad], Temporaries(board.State));
        Assert.Equal(Cad, board.State.Selected);
        Assert.Equal([Cad, Usd, Eur, Jpy, Chf], Codes(board.State));
    }

    [Fact]
    public void SetSource_SelectedFavoriteBecomesSource_SelectionFollowsOldSource()
    {
        using var ctx = NewContext();
        var board = ctx.Create();
        board.ShowTemporary(Cad);
        board.Select(Gbp);

        board.SetSource(Gbp);

        Assert.Equal(Eur, board.State.Selected);
        Assert.Equal([Cad], Temporaries(board.State));
    }

    [Fact]
    public void SetSource_UnselectedTemporary_ReplacedByOldSource_SelectionKept()
    {
        using var ctx = NewContext();
        var board = ctx.Create();
        board.ShowTemporary(Cad);
        board.Select(Jpy);

        board.SetSource(Cad);

        Assert.Equal(Cad, board.State.Source);
        Assert.Equal([Eur], Temporaries(board.State));
        Assert.Equal(Jpy, board.State.Selected);
    }

    // ---- External change of the favorites ----

    [Fact]
    public void SyncFromPreferences_TemporaryBecameFavorite_LeavesTemporaries_SelectionKept()
    {
        using var ctx = NewContext();
        var board = ctx.Create();
        board.ShowTemporary(Cad);
        ctx.TakeCount();

        var external = DefaultPreferences();
        external.Favorites = ["USD", "GBP", "CAD"];
        ctx.Preferences.ReplaceExternally(external);

        Assert.Equal([Usd, Gbp, Cad], Codes(board.State));
        Assert.Empty(Temporaries(board.State));
        Assert.Equal(Cad, board.State.Selected);
        Assert.Equal(1, ctx.TakeCount());
    }

    [Fact]
    public void SyncFromPreferences_SelectedTemporaryKept()
    {
        using var ctx = NewContext();
        var board = ctx.Create();
        board.ShowTemporary(Cad);

        var external = DefaultPreferences();
        external.Favorites = ["GBP"];
        ctx.Preferences.ReplaceExternally(external);

        Assert.Equal([Cad, Gbp], Codes(board.State));
        Assert.Equal(Cad, board.State.Selected);
    }

    private static RateSeries Series(CurrencyCode @base, CurrencyCode quote, params double[] values)
    {
        var last = new DateOnly(2026, 11, 29);
        var points = new RatePoint[values.Length];
        for (int i = 0; i < values.Length; i++) points[i] = new RatePoint(last.AddDays(i - values.Length + 1), values[i]);
        return new RateSeries(@base, quote, points, IsStale: false);
    }
}
