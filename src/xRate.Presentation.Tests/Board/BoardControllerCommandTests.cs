using xRate.Core.Currencies;
using xRate.Core.History;
using xRate.Core.Settings;
using xRate.Presentation.Board;
using xRate.Presentation.Tests.Fakes;
using static xRate.Presentation.Tests.Board.BoardTestContext;

namespace xRate.Presentation.Tests.Board;

/// <summary>Commandes du contrôleur : état initial, saisie source, Swap, sélection, taux inconnu, boucles, thread UI.</summary>
public class BoardControllerCommandTests
{
    private static FavoriteQuoteView Row(BoardState state, CurrencyCode code)
    {
        var q = state.Quotes.Single(x => x.Currency.Code == code);
        return new FavoriteQuoteView(q.Amount, q.Rate);
    }

    private sealed record FavoriteQuoteView(double? Amount, double? Rate);

    [Fact]
    public void Create_ReadsPreferences()
    {
        using var ctx = new BoardTestContext();
        var board = ctx.Create();

        var state = board.State;
        Assert.Equal(Eur, state.Source);
        Assert.Equal("100", state.SourceText);
        Assert.Equal(100, state.Amount);
        Assert.True(state.Driver.IsSource);
        Assert.Equal(Usd, state.Selected);
        Assert.Null(state.Error);
        Assert.Equal([Usd, Gbp, Jpy, Chf], state.Quotes.Select(q => q.Currency.Code));
        Assert.Equal(110, Row(state, Usd).Amount!.Value, Tolerance);
        Assert.Equal("US dollar", state.Quotes[0].Currency.Name);
        Assert.Equal(0, ctx.StateChangedCount);
    }

    [Fact]
    public void Create_NoAmountRemembered_UsesDefaultText()
    {
        var p = DefaultPreferences();
        p.LastAmountText = null;
        using var ctx = new BoardTestContext(p);

        var board = ctx.Create();

        Assert.Equal("1", board.State.SourceText);
        Assert.Equal(1, board.State.Amount);
    }

    [Fact]
    public void UnknownRate_RowShowsNoAmountAndCannotBeEdited()
    {
        using var ctx = new BoardTestContext();
        var board = ctx.Create();
        var before = board.State;

        Assert.Null(Row(before, Chf).Rate);
        Assert.Null(Row(before, Chf).Amount);

        Assert.False(board.SetRowText(Chf, "10"));
        Assert.Same(before, board.State);
        Assert.Equal(0, ctx.StateChangedCount);
    }

    [Theory]
    [InlineData("")]
    [InlineData("abc")]
    [InlineData("10 usd")]
    [InlineData("$10")]
    [InlineData("10 +")]
    [InlineData("10/0")]
    [InlineData("2000000000000")]
    public void SetRowText_Invalid_ReturnsFalseAndKeepsState(string text)
    {
        using var ctx = new BoardTestContext();
        var board = ctx.Create();
        board.SetRowText(Gbp, "17");
        var before = board.State;
        ctx.TakeCount();

        Assert.False(board.SetRowText(Usd, text));

        Assert.Same(before, board.State);
        Assert.Equal(0, ctx.StateChangedCount);
    }

    [Fact]
    public void SetRowText_NotAFavorite_ReturnsFalse()
    {
        using var ctx = new BoardTestContext();
        var board = ctx.Create();

        Assert.False(board.SetRowText(Eur, "10"));
        Assert.True(board.State.Driver.IsSource);
    }

    [Fact]
    public void UnchangedText_HasNoEffect()
    {
        using var ctx = new BoardTestContext();
        var board = ctx.Create();

        board.SetSourceText("100");
        Assert.Equal(0, ctx.TakeCount());

        Assert.True(board.SetRowText(Usd, "123.45"));
        var pinned = board.State;
        Assert.Equal(1, ctx.TakeCount());

        Assert.True(board.SetRowText(Usd, "123.45"));
        Assert.Same(pinned, board.State);
        Assert.Equal(0, ctx.TakeCount());
    }

    [Fact]
    public async Task EachCommand_RaisesStateChangedExactlyOnce_AndOwnSaveDoesNotLoop()
    {
        using var ctx = new BoardTestContext();
        var board = ctx.Create();

        board.SetSourceText("200");
        Assert.Equal(1, ctx.TakeCount());

        Assert.True(board.SetRowText(Usd, "50"));
        Assert.Equal(1, ctx.TakeCount());

        board.SetSource(Gbp);
        Assert.Equal(1, ctx.TakeCount());

        board.Select(Jpy);
        Assert.Equal(1, ctx.TakeCount());

        board.Swap();
        Assert.Equal(1, ctx.TakeCount());

        await board.RefreshAsync(TestContext.Current.CancellationToken);
        Assert.Equal(0, ctx.TakeCount()); // taux inchangés : rien à republier

        await ctx.Updater.FlushAsync();
        Assert.Equal(1, ctx.Preferences.SaveCount);
        Assert.Equal(0, ctx.TakeCount()); // Changed de notre propre écriture : aucun effet

        ctx.Rates.RaiseSyncStateChanged();
        Assert.Equal(0, ctx.TakeCount());
    }

    [Fact]
    public void SetSourceText_TooHigh_ShowsErrorAndClearsAmounts()
    {
        using var ctx = new BoardTestContext();
        var board = ctx.Create();

        board.SetSourceText("2000000000000");

        Assert.Equal("Amount too high", board.State.Error);
        Assert.Equal(BoardInputError.AmountTooHigh, board.State.ErrorKind);
        Assert.Null(board.State.Amount);
        Assert.All(board.State.Quotes, q => Assert.Null(q.Amount));
        Assert.Equal(1.1, Row(board.State, Usd).Rate!.Value, Tolerance);

        board.SetSourceText("3");
        Assert.Null(board.State.Error);
        Assert.Equal(BoardInputError.None, board.State.ErrorKind);
        Assert.Equal(3, board.State.Amount);
    }

    [Theory]
    [InlineData("10/0")]
    [InlineData("0/0")]
    [InlineData("$10/0")]
    [InlineData("10/0 usd")]
    [InlineData("5+10/(2-2)")]
    public void SetSourceText_DivisionByZero_DistinctErrorAndClearsAmounts(string text)
    {
        using var ctx = new BoardTestContext();
        var board = ctx.Create();

        board.SetSourceText(text);

        Assert.Equal(BoardInputError.DivisionByZero, board.State.ErrorKind);
        Assert.Equal("Can't divide by zero", board.State.Error);
        Assert.Null(board.State.Amount);
        Assert.All(board.State.Quotes, q => Assert.Null(q.Amount));
    }

    [Theory]
    [InlineData("2000000000000")]
    [InlineData("2000000000000 +")]
    [InlineData("1000000*1000000*1000000")]
    public void SetSourceText_OutOfLimits_IsAmountTooHigh(string text)
    {
        using var ctx = new BoardTestContext();
        var board = ctx.Create();

        board.SetSourceText(text);

        Assert.Equal(BoardInputError.AmountTooHigh, board.State.ErrorKind);
        Assert.Equal("Amount too high", board.State.Error);
    }

    [Fact]
    public void SetSourceText_ErrorTexts_FromOptions()
    {
        using var ctx = new BoardTestContext();
        var board = ctx.Create(new BoardControllerOptions { DivisionByZeroText = "÷0" });

        board.SetSourceText("1/0");

        Assert.Equal("÷0", board.State.Error);
    }

    [Fact]
    public void SetSourceText_Empty_NoAmountNoError()
    {
        using var ctx = new BoardTestContext();
        var board = ctx.Create();

        board.SetSourceText("");

        Assert.Null(board.State.Amount);
        Assert.Null(board.State.Error);
    }

    [Fact]
    public void SetSourceText_WithCurrency_ChangesSourceLikeV11()
    {
        using var ctx = new BoardTestContext();
        var board = ctx.Create();

        board.SetSourceText("50 gbp");

        var state = board.State;
        Assert.Equal(Gbp, state.Source);
        Assert.Equal(50, state.Amount);
        Assert.Equal("50 gbp", state.SourceText);
        Assert.Equal([Usd, Eur, Jpy, Chf], state.Quotes.Select(q => q.Currency.Code));
        Assert.Equal(50 / 0.85, Row(state, Eur).Amount!.Value, Tolerance);
        Assert.Equal(1, ctx.StateChangedCount);
    }

    [Fact]
    public void Swap_ExchangesSourceAndSelected_KeepsSourceTextLikeV11()
    {
        using var ctx = new BoardTestContext();
        var board = ctx.Create();
        board.SetSourceText("100");

        board.Swap();

        var state = board.State;
        Assert.Equal(Usd, state.Source);
        Assert.Equal(Eur, state.Selected);
        Assert.Equal("100", state.SourceText);
        Assert.Equal(100, state.Amount);
        Assert.True(state.Driver.IsSource);
        Assert.Equal([Eur, Gbp, Jpy, Chf], state.Quotes.Select(q => q.Currency.Code));
        Assert.Equal(100 / 1.1, Row(state, Eur).Amount!.Value, Tolerance);
        Assert.Equal(100 / 1.1 * 0.85, Row(state, Gbp).Amount!.Value, Tolerance);

        board.Swap();

        Assert.Equal(Eur, board.State.Source);
        Assert.Equal(Usd, board.State.Selected);
        Assert.Equal([Usd, Gbp, Jpy, Chf], board.State.Quotes.Select(q => q.Currency.Code));
        Assert.Equal(110, Row(board.State, Usd).Amount!.Value, Tolerance);
    }

    [Fact]
    public async Task Swap_IsPersistedThroughFavoritesManager()
    {
        using var ctx = new BoardTestContext();
        var board = ctx.Create();

        board.Swap();
        await ctx.Updater.FlushAsync();

        AppPreferences saved = ctx.Preferences.Current;
        Assert.Equal("USD", saved.SourceCurrency);
        Assert.Equal(["EUR", "GBP", "JPY", "CHF"], saved.Favorites);
        Assert.Equal("EUR", saved.SelectedFavorite);
        Assert.Equal(1, ctx.Preferences.SaveCount);
    }

    [Fact]
    public void Swap_NoFavorite_DoesNothing()
    {
        var p = DefaultPreferences();
        p.Favorites = [];
        using var ctx = new BoardTestContext(p);
        var board = ctx.Create();

        board.Swap();

        Assert.Equal(Eur, board.State.Source);
        Assert.Equal(0, ctx.StateChangedCount);
    }

    [Fact]
    public void SetSource_NotAFavorite_DropsOldSource()
    {
        using var ctx = new BoardTestContext();
        var board = ctx.Create();

        board.SetSource(CurrencyCode.Parse("CAD"));

        Assert.Equal(CurrencyCode.Parse("CAD"), board.State.Source);
        Assert.Equal([Usd, Gbp, Jpy, Chf], board.State.Quotes.Select(q => q.Currency.Code));
    }

    [Fact]
    public void SetSource_Same_DoesNothing()
    {
        using var ctx = new BoardTestContext();
        var board = ctx.Create();

        board.SetSource(Eur);

        Assert.Equal(0, ctx.StateChangedCount);
    }

    [Fact]
    public async Task Select_ChangesSelectionAndPersists()
    {
        using var ctx = new BoardTestContext();
        var board = ctx.Create();

        board.Select(Gbp);
        board.Select(Gbp);
        board.Select(Eur); // pas une favorite

        Assert.Equal(Gbp, board.State.Selected);
        Assert.Equal(1, ctx.StateChangedCount);
        await ctx.Updater.FlushAsync();
        Assert.Equal("GBP", ctx.Preferences.Current.SelectedFavorite);
    }

    [Fact]
    public void Sparklines_AreLoadedForCurrentSource()
    {
        using var ctx = new BoardTestContext();
        ctx.History.Sparklines["USD"] = Series(Eur, Usd, 1.0, 1.02, 1.05, 1.1);

        var board = ctx.Create();

        var usd = board.State.Quotes.Single(q => q.Currency.Code == Usd);
        Assert.NotNull(usd.Sparkline);
        Assert.NotNull(usd.ChangePercent7d);
        Assert.Equal(1, ctx.History.SparklineRequests);

        board.SetSource(Gbp);
        Assert.Equal(2, ctx.History.SparklineRequests);
        Assert.All(board.State.Quotes, q => Assert.Null(q.Sparkline)); // série EUR/USD ignorée pour la base GBP
    }

    [Fact]
    public void Sparklines_RemoveFavorite_KeepsLoadedCurves()
    {
        using var ctx = new BoardTestContext();
        ctx.History.Sparklines["USD"] = Series(Eur, Usd, 1.0, 1.02, 1.05, 1.1);
        var board = ctx.Create();
        Assert.Equal(1, ctx.History.SparklineRequests);

        Assert.True(board.RemoveFavorite(Gbp));

        Assert.Equal(1, ctx.History.SparklineRequests); // les courbes déjà chargées suffisent
        Assert.NotNull(board.State.Quotes.Single(q => q.Currency.Code == Usd).Sparkline);
    }

    [Fact]
    public void Sparklines_NotLoadedUntilFirstSubscriber()
    {
        using var ctx = new BoardTestContext();
        ctx.History.Sparklines["USD"] = Series(Eur, Usd, 1.0, 1.02, 1.05, 1.1);
        using var board = new BoardController(ctx.Rates, ctx.Preferences, ctx.Updater, ctx.History, ctx.Catalog, ctx.Dispatcher);

        board.SetSource(Gbp);
        board.SetSource(Eur);
        Assert.Equal(0, ctx.History.SparklineRequests); // personne n'affiche le tableau : ni réseau ni cache

        board.StateChanged += (_, _) => { };
        Assert.Equal(1, ctx.History.SparklineRequests);
        Assert.NotNull(board.State.Quotes.Single(q => q.Currency.Code == Usd).Sparkline);

        board.StateChanged += (_, _) => { };
        Assert.Equal(1, ctx.History.SparklineRequests); // un seul chargement initial

        board.SetSource(Gbp);
        Assert.Equal(2, ctx.History.SparklineRequests); // puis les courbes suivent la source
    }

    [Fact]
    public async Task Sparklines_RefreshAsync_LoadsWithoutSubscriber()
    {
        using var ctx = new BoardTestContext();
        using var board = new BoardController(ctx.Rates, ctx.Preferences, ctx.Updater, ctx.History, ctx.Catalog, ctx.Dispatcher);

        await board.RefreshAsync(TestContext.Current.CancellationToken);

        Assert.Equal(1, ctx.History.SparklineRequests);
    }

    [Fact]
    public async Task Commands_AfterDispose_AreIgnored()
    {
        using var ctx = new BoardTestContext();
        var board = ctx.Create();
        var before = board.State;
        int requests = ctx.History.SparklineRequests;

        board.Dispose();

        board.SetSourceText("50 gbp");
        Assert.False(board.SetRowText(Usd, "10"));
        board.SetSource(Gbp);
        board.Swap();
        board.Select(Gbp);
        await board.RefreshAsync(TestContext.Current.CancellationToken);
        board.StateChanged += (_, _) => { };

        Assert.Same(before, board.State);
        Assert.Equal(0, ctx.StateChangedCount);
        Assert.Equal(requests, ctx.History.SparklineRequests);
    }

    [Fact]
    public async Task UiQueueShutDown_DoesNotHang()
    {
        var dispatcher = new QueuedDispatcher { HasThreadAccess = false, IsShutDown = true };
        using var ctx = new BoardTestContext(dispatcher: dispatcher);
        var board = ctx.Create(); // premier abonné : chargement des courbes, retour UI impossible

        var refresh = board.RefreshAsync(TestContext.Current.CancellationToken);
        var finished = await Task.WhenAny(refresh, Task.Delay(TimeSpan.FromSeconds(5), TestContext.Current.CancellationToken));

        Assert.Same(refresh, finished);
        await refresh; // terminé sans exception
        Assert.Equal(0, ctx.History.SparklineRequests);
        Assert.Equal(0, dispatcher.Pending);
    }

    [Fact]
    public void ServiceEvents_AreBroughtBackToUiThread()
    {
        var dispatcher = new QueuedDispatcher { HasThreadAccess = true };
        using var ctx = new BoardTestContext(dispatcher: dispatcher);
        var board = ctx.Create();
        dispatcher.RunAll();
        ctx.TakeCount();

        dispatcher.HasThreadAccess = false; // événements levés depuis un autre thread
        ctx.Rates.RatesFromEur["USD"] = 1.3;
        ctx.Rates.RaiseSyncStateChanged();

        Assert.Equal(0, ctx.StateChangedCount);
        Assert.Equal(1, dispatcher.Pending);

        dispatcher.RunAll();

        Assert.Equal(1, ctx.TakeCount());
        Assert.Equal(130, board.State.Quotes.Single(q => q.Currency.Code == Usd).Amount!.Value, Tolerance);
    }

    [Fact]
    public void Dispose_UnsubscribesFromServices()
    {
        using var ctx = new BoardTestContext();
        var board = ctx.Create();

        board.Dispose();
        ctx.Rates.RatesFromEur["USD"] = 1.3;
        ctx.Rates.RaiseSyncStateChanged();

        Assert.Equal(0, ctx.StateChangedCount);
    }

    private static RateSeries Series(CurrencyCode @base, CurrencyCode quote, params double[] values)
    {
        var last = new DateOnly(2026, 11, 29);
        var points = new RatePoint[values.Length];
        for (int i = 0; i < values.Length; i++) points[i] = new RatePoint(last.AddDays(i - values.Length + 1), values[i]);
        return new RateSeries(@base, quote, points, IsStale: false);
    }
}
