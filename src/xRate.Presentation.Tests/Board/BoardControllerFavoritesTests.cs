using System.Globalization;
using xRate.Core.Currencies;
using xRate.Core.Settings;
using xRate.Presentation.Board;
using static xRate.Presentation.Tests.Board.BoardTestContext;

namespace xRate.Presentation.Tests.Board;

/// <summary>Favorites du tableau (ajout, retrait, déplacement, persistance) et rafraîchissement conditionnel.</summary>
public class BoardControllerFavoritesTests
{
    private static readonly CurrencyCode Cad = CurrencyCode.Parse("CAD");

    private static IEnumerable<CurrencyCode> Codes(BoardState state) => state.Quotes.Select(q => q.Currency.Code);

    // ---- Ajout ----

    [Fact]
    public async Task AddFavorite_AppendsPublishesAndPersists()
    {
        using var ctx = new BoardTestContext();
        var board = ctx.Create();

        Assert.Equal(AddFavoriteResult.Added, board.AddFavorite(Cad));

        Assert.Equal([Usd, Gbp, Jpy, Chf, Cad], Codes(board.State));
        Assert.Equal(Usd, board.State.Selected);
        Assert.Equal(1, ctx.TakeCount());

        await ctx.Updater.FlushAsync();
        Assert.Equal(["USD", "GBP", "JPY", "CHF", "CAD"], ctx.Preferences.Current.Favorites);
        Assert.Equal("USD", ctx.Preferences.Current.SelectedFavorite);
        Assert.Equal(0, ctx.TakeCount()); // Changed de notre propre écriture : aucun effet
    }

    [Fact]
    public void AddFavorite_Duplicate_ReturnsAlreadyPresent_NoChange()
    {
        using var ctx = new BoardTestContext();
        var board = ctx.Create();
        var before = board.State;

        Assert.Equal(AddFavoriteResult.AlreadyPresent, board.AddFavorite(Gbp));

        Assert.Same(before, board.State);
        Assert.Equal(0, ctx.TakeCount());
        Assert.False(ctx.Updater.HasPendingChanges);
    }

    [Fact]
    public void AddFavorite_Source_ReturnsIsSource_NoChange()
    {
        using var ctx = new BoardTestContext();
        var board = ctx.Create();

        Assert.Equal(AddFavoriteResult.IsSource, board.AddFavorite(Eur));

        Assert.Equal([Usd, Gbp, Jpy, Chf], Codes(board.State));
        Assert.Equal(0, ctx.TakeCount());
        Assert.False(ctx.Updater.HasPendingChanges);
    }

    [Fact]
    public void AddFavorite_UnknownCode_ReturnsInvalidCode()
    {
        using var ctx = new BoardTestContext();
        var board = ctx.Create();

        Assert.Equal(AddFavoriteResult.InvalidCode, board.AddFavorite(CurrencyCode.Parse("QQQ")));

        Assert.Equal(0, ctx.TakeCount());
        Assert.False(ctx.Updater.HasPendingChanges);
    }

    [Fact]
    public void AddFavorite_AtLimitOf12_ReturnsLimitReached()
    {
        Assert.Equal(12, AppPreferences.MaxFavorites);
        var prefs = DefaultPreferences();
        prefs.Favorites = ["USD", "GBP", "JPY", "CAD", "AUD", "SEK", "PLN", "BRL", "INR", "SGD", "THB", "KRW"];
        using var ctx = new BoardTestContext(prefs);
        var board = ctx.Create();
        Assert.Equal(12, board.State.Quotes.Count);

        Assert.Equal(AddFavoriteResult.LimitReached, board.AddFavorite(CurrencyCode.Parse("TRY")));

        Assert.Equal(12, board.State.Quotes.Count);
        Assert.Equal(0, ctx.TakeCount());
        Assert.False(ctx.Updater.HasPendingChanges);
    }

    [Fact]
    public async Task AddFavorite_WhenEmpty_SelectsNewFavorite()
    {
        var prefs = DefaultPreferences();
        prefs.Favorites = [];
        prefs.SelectedFavorite = null;
        using var ctx = new BoardTestContext(prefs);
        var board = ctx.Create();
        Assert.Null(board.State.Selected);

        Assert.Equal(AddFavoriteResult.Added, board.AddFavorite(Usd));

        Assert.Equal(Usd, board.State.Selected);
        Assert.Equal(110, board.State.Quotes.Single().Amount!.Value, Tolerance);
        await ctx.Updater.FlushAsync();
        Assert.Equal("USD", ctx.Preferences.Current.SelectedFavorite);
    }

    // ---- Retrait ----

    [Fact]
    public async Task RemoveFavorite_NotSelected_KeepsSelectionAndPersists()
    {
        using var ctx = new BoardTestContext();
        var board = ctx.Create();

        Assert.True(board.RemoveFavorite(Jpy));

        Assert.Equal([Usd, Gbp, Chf], Codes(board.State));
        Assert.Equal(Usd, board.State.Selected);
        Assert.Equal(1, ctx.TakeCount());
        await ctx.Updater.FlushAsync();
        Assert.Equal(["USD", "GBP", "CHF"], ctx.Preferences.Current.Favorites);
        Assert.Equal("USD", ctx.Preferences.Current.SelectedFavorite);
    }

    [Fact]
    public async Task RemoveFavorite_Selected_SelectsNextRow()
    {
        using var ctx = new BoardTestContext();
        var board = ctx.Create();
        board.Select(Gbp);
        ctx.TakeCount();

        Assert.True(board.RemoveFavorite(Gbp));

        Assert.Equal(Jpy, board.State.Selected);
        Assert.Equal(1, ctx.TakeCount());
        await ctx.Updater.FlushAsync();
        Assert.Equal(["USD", "JPY", "CHF"], ctx.Preferences.Current.Favorites);
        Assert.Equal("JPY", ctx.Preferences.Current.SelectedFavorite);
    }

    [Fact]
    public async Task RemoveFavorite_SelectedLastRow_SelectsPreviousRow()
    {
        using var ctx = new BoardTestContext();
        var board = ctx.Create();
        board.Select(Chf);

        Assert.True(board.RemoveFavorite(Chf));

        Assert.Equal(Jpy, board.State.Selected);
        await ctx.Updater.FlushAsync();
        Assert.Equal("JPY", ctx.Preferences.Current.SelectedFavorite);
    }

    [Fact]
    public void RemoveFavorite_OnlyRow_ClearsSelection()
    {
        var prefs = DefaultPreferences();
        prefs.Favorites = ["USD"];
        using var ctx = new BoardTestContext(prefs);
        var board = ctx.Create();

        Assert.True(board.RemoveFavorite(Usd));

        Assert.Empty(board.State.Quotes);
        Assert.Null(board.State.Selected);
    }

    [Fact]
    public void RemoveFavorite_PinnedRow_DropsPin()
    {
        using var ctx = new BoardTestContext();
        var board = ctx.Create(new BoardControllerOptions { FormatAmount = v => v.ToString("R", CultureInfo.InvariantCulture) });
        Assert.True(board.SetRowText(Gbp, "85"));
        double sourceAmount = board.State.Amount!.Value;
        ctx.TakeCount();

        Assert.True(board.RemoveFavorite(Gbp));

        var state = board.State;
        Assert.True(state.Driver.IsSource);
        Assert.Equal(sourceAmount, state.Amount!.Value, Tolerance);
        Assert.Equal(sourceAmount * 1.1, state.Quotes.Single(q => q.Currency.Code == Usd).Amount!.Value, Tolerance);
        Assert.Equal(1, ctx.TakeCount());
    }

    [Fact]
    public void RemoveFavorite_OtherRow_KeepsPin()
    {
        using var ctx = new BoardTestContext();
        var board = ctx.Create();
        board.SetRowText(Gbp, "85");

        Assert.True(board.RemoveFavorite(Jpy));

        Assert.Equal(AmountDriver.Row(Gbp, 85), board.State.Driver);
    }

    [Fact]
    public void RemoveFavorite_Absent_ReturnsFalse_NoChange()
    {
        using var ctx = new BoardTestContext();
        var board = ctx.Create();

        Assert.False(board.RemoveFavorite(Cad));

        Assert.Equal(0, ctx.TakeCount());
        Assert.False(ctx.Updater.HasPendingChanges);
    }

    // ---- Déplacement ----

    [Fact]
    public async Task MoveFavorite_ReordersAndPersists()
    {
        using var ctx = new BoardTestContext();
        var board = ctx.Create();

        Assert.True(board.MoveFavorite(0, 2));

        Assert.Equal([Gbp, Jpy, Usd, Chf], Codes(board.State));
        Assert.Equal(Usd, board.State.Selected);
        Assert.Equal(1, ctx.TakeCount());
        await ctx.Updater.FlushAsync();
        Assert.Equal(["GBP", "JPY", "USD", "CHF"], ctx.Preferences.Current.Favorites);
    }

    [Fact]
    public async Task MoveFavorite_ToFront_Persists()
    {
        using var ctx = new BoardTestContext();
        var board = ctx.Create();

        Assert.True(board.MoveFavorite(3, 0));

        Assert.Equal([Chf, Usd, Gbp, Jpy], Codes(board.State));
        await ctx.Updater.FlushAsync();
        Assert.Equal(["CHF", "USD", "GBP", "JPY"], ctx.Preferences.Current.Favorites);
    }

    [Fact]
    public async Task MoveFavorite_PersistsByCode_WhenFileHasIgnoredEntries()
    {
        var prefs = DefaultPreferences();
        prefs.Favorites = ["USD", "EUR", "GBP", "JPY", "CHF"]; // EUR = source, écartée de l'affichage
        using var ctx = new BoardTestContext(prefs);
        var board = ctx.Create();
        Assert.Equal([Usd, Gbp, Jpy, Chf], Codes(board.State));

        Assert.True(board.MoveFavorite(2, 0));

        Assert.Equal([Jpy, Usd, Gbp, Chf], Codes(board.State));
        await ctx.Updater.FlushAsync();
        Assert.Equal(["JPY", "USD", "EUR", "GBP", "CHF"], ctx.Preferences.Current.Favorites);
    }

    [Theory]
    [InlineData(-1, 0)]
    [InlineData(0, 4)]
    [InlineData(4, 0)]
    public void MoveFavorite_OutOfRange_ReturnsFalse(int from, int to)
    {
        using var ctx = new BoardTestContext();
        var board = ctx.Create();

        Assert.False(board.MoveFavorite(from, to));

        Assert.Equal(0, ctx.TakeCount());
        Assert.False(ctx.Updater.HasPendingChanges);
    }

    [Fact]
    public void MoveFavorite_SameIndex_ReturnsTrue_NoChange()
    {
        using var ctx = new BoardTestContext();
        var board = ctx.Create();

        Assert.True(board.MoveFavorite(1, 1));

        Assert.Equal(0, ctx.TakeCount());
        Assert.False(ctx.Updater.HasPendingChanges);
    }

    // ---- Rafraîchissement conditionnel ----

    [Theory]
    [InlineData(-120, true)]   // 2 h : périmé
    [InlineData(-60, true)]    // StaleAfter atteint
    [InlineData(-59, false)]
    [InlineData(-10, false)]
    [InlineData(10, true)]     // horodatage trop dans le futur (horloge décalée)
    public async Task RefreshIfStaleAsync_RefreshesOnlyWhenStale(int ageMinutes, bool expected)
    {
        using var ctx = new BoardTestContext();
        ctx.Rates.LastSyncUtc = ctx.Clock.GetUtcNow().UtcDateTime.AddMinutes(ageMinutes);
        var board = ctx.Create(new BoardControllerOptions { TimeProvider = ctx.Clock });

        bool refreshed = await board.RefreshIfStaleAsync(TestContext.Current.CancellationToken);

        Assert.Equal(expected, refreshed);
        Assert.Equal(expected ? 1 : 0, ctx.Rates.RefreshCount);
    }

    [Fact]
    public async Task RefreshIfStaleAsync_NeverSynced_Refreshes()
    {
        using var ctx = new BoardTestContext();
        ctx.Rates.LastSyncUtc = null;
        var board = ctx.Create(new BoardControllerOptions { TimeProvider = ctx.Clock });

        Assert.True(await board.RefreshIfStaleAsync(TestContext.Current.CancellationToken));
        Assert.Equal(1, ctx.Rates.RefreshCount);
    }

    [Fact]
    public async Task RefreshIfStaleAsync_AlreadySyncing_DoesNotRestart()
    {
        using var ctx = new BoardTestContext();
        ctx.Rates.LastSyncUtc = null;
        ctx.Rates.IsSyncing = true;
        var board = ctx.Create(new BoardControllerOptions { TimeProvider = ctx.Clock });

        Assert.False(await board.RefreshIfStaleAsync(TestContext.Current.CancellationToken));
        Assert.Equal(0, ctx.Rates.RefreshCount);
    }

    [Fact]
    public void AddFavorite_AfterDispose_ReturnsInvalidCode()
    {
        using var ctx = new BoardTestContext();
        var board = ctx.Create();
        board.Dispose();

        Assert.Equal(AddFavoriteResult.InvalidCode, board.AddFavorite(Cad));
    }

    [Fact]
    public async Task RefreshIfStaleAsync_Stale_PublishesNewRates()
    {
        using var ctx = new BoardTestContext();
        ctx.Rates.LastSyncUtc = ctx.Clock.GetUtcNow().UtcDateTime.AddHours(-3);
        var board = ctx.Create(new BoardControllerOptions { TimeProvider = ctx.Clock });
        ctx.TakeCount();

        ctx.Rates.RatesFromEur["USD"] = 1.2;
        await board.RefreshIfStaleAsync(TestContext.Current.CancellationToken);

        Assert.Equal(120, board.State.Quotes.Single(q => q.Currency.Code == Usd).Amount!.Value, Tolerance);
        Assert.True(ctx.TakeCount() >= 1);
    }
}
