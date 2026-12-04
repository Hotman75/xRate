using xRate.Core.Currencies;
using xRate.Core.Settings;
using xRate.Presentation.Board;
using static xRate.Presentation.Tests.Board.BoardTestContext;

namespace xRate.Presentation.Tests.Board;

/// <summary>
/// Race between our writes and the Changed they cause: a command that arrives during a write
/// must not be undone by rereading a file that is not yet up to date; an external change is still followed.
/// </summary>
public class BoardControllerPersistenceTests
{
    private static readonly CurrencyCode Cad = CurrencyCode.Parse("CAD");

    private static IEnumerable<CurrencyCode> Codes(BoardState state) => state.Quotes.Select(q => q.Currency.Code);

    [Fact]
    public async Task Remove_WhileWriting_NotRevertedByOwnChanged()
    {
        using var ctx = new BoardTestContext();
        var board = ctx.Create();
        var gate = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        ctx.Preferences.SaveGate = gate.Task;

        Assert.True(board.RemoveFavorite(Usd));
        var flush = ctx.Updater.FlushAsync();
        await ctx.Preferences.SaveStarted.Task.WaitAsync(TestContext.Current.CancellationToken);

        Assert.True(board.RemoveFavorite(Gbp)); // during the write of the first removal
        gate.SetResult();
        await flush;

        // The file only contains the first removal so far: GBP must not reappear.
        Assert.Equal(["GBP", "JPY", "CHF"], ctx.Preferences.Current.Favorites);
        Assert.Equal([Jpy, Chf], Codes(board.State));

        ctx.Preferences.SaveGate = null;
        await ctx.Updater.FlushAsync();
        Assert.Equal(["JPY", "CHF"], ctx.Preferences.Current.Favorites);
        Assert.Equal([Jpy, Chf], Codes(board.State));
    }

    [Fact]
    public async Task MoveRepeated_WhileWriting_KeepsFinalOrder()
    {
        using var ctx = new BoardTestContext();
        var board = ctx.Create();
        var gate = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        ctx.Preferences.SaveGate = gate.Task;

        Assert.True(board.MoveFavorite(0, 3)); // GBP, JPY, CHF, USD
        var flush = ctx.Updater.FlushAsync();
        await ctx.Preferences.SaveStarted.Task.WaitAsync(TestContext.Current.CancellationToken);

        Assert.True(board.MoveFavorite(0, 3)); // JPY, CHF, USD, GBP
        gate.SetResult();
        await flush;
        Assert.Equal([Jpy, Chf, Usd, Gbp], Codes(board.State));

        ctx.Preferences.SaveGate = null;
        await ctx.Updater.FlushAsync();
        Assert.Equal(["JPY", "CHF", "USD", "GBP"], ctx.Preferences.Current.Favorites);
        Assert.Equal([Jpy, Chf, Usd, Gbp], Codes(board.State));
    }

    [Fact]
    public async Task ChangeSource_WhileWriting_NotRevertedByOwnChanged()
    {
        using var ctx = new BoardTestContext();
        var board = ctx.Create();
        var gate = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        ctx.Preferences.SaveGate = gate.Task;

        board.SetSource(Usd); // USD becomes the source, EUR replaces it among the favorites
        var flush = ctx.Updater.FlushAsync();
        await ctx.Preferences.SaveStarted.Task.WaitAsync(TestContext.Current.CancellationToken);

        Assert.True(board.RemoveFavorite(Gbp));
        var expected = Codes(board.State).ToArray();
        gate.SetResult();
        await flush;
        Assert.Equal(expected, Codes(board.State));

        ctx.Preferences.SaveGate = null;
        await ctx.Updater.FlushAsync();
        Assert.Equal(expected.Select(c => c.Value), ctx.Preferences.Current.Favorites);
        Assert.Equal(expected, Codes(board.State));
    }

    [Fact]
    public void ExternalChange_NoPendingWrite_AppliedImmediately()
    {
        using var ctx = new BoardTestContext();
        var board = ctx.Create();

        ctx.Preferences.ReplaceExternally(External(["USD", "JPY"]));

        Assert.Equal([Usd, Jpy], Codes(board.State));
    }

    [Fact]
    public async Task ExternalChange_DuringPendingWrite_AppliedWhenWriteEnds()
    {
        using var ctx = new BoardTestContext();
        var board = ctx.Create();
        Assert.Equal(AddFavoriteResult.Added, board.AddFavorite(Cad)); // write pending (batched save)

        ctx.Preferences.ReplaceExternally(External(["USD", "JPY", "GBP"]));
        Assert.Equal([Usd, Gbp, Jpy, Chf, Cad], Codes(board.State)); // deferred: the file does not have CAD yet

        await ctx.Updater.FlushAsync();

        // The updater applied the add on the file modified from outside: both are kept.
        Assert.Equal(["USD", "JPY", "GBP", "CAD"], ctx.Preferences.Current.Favorites);
        Assert.Equal([Usd, Jpy, Gbp, Cad], Codes(board.State));
    }

    [Fact]
    public async Task ExternalWriteNotYetSeen_DuringPendingFavoriteWrite_KeptAndShown()
    {
        using var ctx = new BoardTestContext();
        var board = ctx.Create();
        Assert.Equal(AddFavoriteResult.Added, board.AddFavorite(Cad)); // batched write pending

        // Favorite added by the extension, not yet signaled (neither Changed nor an up-to-date Current).
        ctx.Preferences.WriteOnDiskUnnoticed(External(["USD", "GBP", "JPY", "CHF", "AUD"]));

        await ctx.Updater.FlushAsync();

        // The updater rereads the file (ReadLatest) before writing: AUD is not overwritten, CAD is added,
        // and the main screen list follows the merged file.
        Assert.Equal(["USD", "GBP", "JPY", "CHF", "AUD", "CAD"], ctx.Preferences.Current.Favorites);
        Assert.Equal(["USD", "GBP", "JPY", "CHF", "AUD", "CAD"], Codes(board.State).Select(c => c.Value));
    }

    [Fact]
    public async Task ExternalChange_WhileOnlyAmountTextPending_AppliedImmediately()
    {
        using var ctx = new BoardTestContext();
        var board = ctx.Create();
        board.SetSourceText("42"); // LastAmountText write pending

        ctx.Preferences.ReplaceExternally(External(["USD", "JPY"]));

        Assert.Equal([Usd, Jpy], Codes(board.State));
        await ctx.Updater.FlushAsync();
        Assert.Equal([Usd, Jpy], Codes(board.State));
        Assert.Equal("42", ctx.Preferences.Current.LastAmountText);
    }

    [Fact]
    public async Task AddRefusedByFile_NoChanged_DisplayResyncedWhenWriteEnds()
    {
        using var ctx = new BoardTestContext();
        var board = ctx.Create();
        ctx.Preferences.RaiseChangedOnSave = false;
        Assert.Equal(AddFavoriteResult.Added, board.AddFavorite(Cad));

        // File filled in the meantime (other process, Changed not yet received): the add is refused there.
        List<string> full = ["USD", "GBP", "JPY", "AUD", "SEK", "PLN", "BRL", "INR", "SGD", "THB", "KRW", "CHF"];
        ctx.Preferences.ReplaceSilently(External(full));
        await ctx.Updater.FlushAsync();

        Assert.Equal(full, ctx.Preferences.Current.Favorites);
        Assert.Equal(full, Codes(board.State).Select(c => c.Value));
    }

    [Fact]
    public async Task MoveRefusedByFile_NoChanged_DisplayResyncedWhenWriteEnds()
    {
        using var ctx = new BoardTestContext();
        var board = ctx.Create();
        ctx.Preferences.RaiseChangedOnSave = false;
        Assert.True(board.MoveFavorite(0, 3)); // GBP, JPY, CHF, USD

        // USD removed from the file in the meantime: the move is refused there.
        ctx.Preferences.ReplaceSilently(External(["GBP", "JPY", "CHF"]));
        await ctx.Updater.FlushAsync();

        Assert.Equal([Gbp, Jpy, Chf], Codes(board.State));
    }

    [Fact]
    public async Task FavoritesWriteFails_DisplayResyncedOnFile()
    {
        using var ctx = new BoardTestContext();
        var board = ctx.Create();
        ctx.Preferences.SaveFailure = new IOException("locked");

        Assert.True(board.RemoveFavorite(Usd));
        Assert.Equal([Gbp, Jpy, Chf], Codes(board.State));
        await ctx.Updater.FlushAsync();

        // Nothing was written: USD comes back, as in the file.
        Assert.Equal(["USD", "GBP", "JPY", "CHF"], ctx.Preferences.Current.Favorites);
        Assert.Equal([Usd, Gbp, Jpy, Chf], Codes(board.State));
    }

    private static AppPreferences External(List<string> favorites) => new()
    {
        SourceCurrency = "EUR",
        Favorites = favorites,
        SelectedFavorite = "USD",
        LastAmountText = "100",
    };
}
