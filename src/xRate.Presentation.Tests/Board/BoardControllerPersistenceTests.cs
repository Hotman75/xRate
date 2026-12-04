using xRate.Core.Currencies;
using xRate.Core.Settings;
using xRate.Presentation.Board;
using static xRate.Presentation.Tests.Board.BoardTestContext;

namespace xRate.Presentation.Tests.Board;

/// <summary>
/// Course entre nos écritures et le Changed qu'elles provoquent : une commande arrivée pendant une écriture
/// ne doit pas être annulée par la relecture d'un fichier pas encore à jour ; un changement externe reste suivi.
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

        Assert.True(board.RemoveFavorite(Gbp)); // pendant l'écriture du premier retrait
        gate.SetResult();
        await flush;

        // Le fichier ne contient encore que le premier retrait : GBP ne doit pas réapparaître.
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

        board.SetSource(Usd); // USD devient source, EUR la remplace parmi les favorites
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
        Assert.Equal(AddFavoriteResult.Added, board.AddFavorite(Cad)); // écriture en attente (sauvegarde regroupée)

        ctx.Preferences.ReplaceExternally(External(["USD", "JPY", "GBP"]));
        Assert.Equal([Usd, Gbp, Jpy, Chf, Cad], Codes(board.State)); // différé : le fichier n'a pas encore CAD

        await ctx.Updater.FlushAsync();

        // L'updater a appliqué l'ajout sur le fichier modifié de l'extérieur : les deux sont conservés.
        Assert.Equal(["USD", "JPY", "GBP", "CAD"], ctx.Preferences.Current.Favorites);
        Assert.Equal([Usd, Jpy, Gbp, Cad], Codes(board.State));
    }

    [Fact]
    public async Task ExternalWriteNotYetSeen_DuringPendingFavoriteWrite_KeptAndShown()
    {
        using var ctx = new BoardTestContext();
        var board = ctx.Create();
        Assert.Equal(AddFavoriteResult.Added, board.AddFavorite(Cad)); // écriture regroupée en attente

        // Favorite ajoutée par l'extension, pas encore signalée (ni Changed, ni Current à jour).
        ctx.Preferences.WriteOnDiskUnnoticed(External(["USD", "GBP", "JPY", "CHF", "AUD"]));

        await ctx.Updater.FlushAsync();

        // L'updater relit le fichier (ReadLatest) avant d'écrire : AUD n'est pas écrasée, CAD est ajoutée,
        // et la liste de l'écran principal suit le fichier fusionné.
        Assert.Equal(["USD", "GBP", "JPY", "CHF", "AUD", "CAD"], ctx.Preferences.Current.Favorites);
        Assert.Equal(["USD", "GBP", "JPY", "CHF", "AUD", "CAD"], Codes(board.State).Select(c => c.Value));
    }

    [Fact]
    public async Task ExternalChange_WhileOnlyAmountTextPending_AppliedImmediately()
    {
        using var ctx = new BoardTestContext();
        var board = ctx.Create();
        board.SetSourceText("42"); // écriture de LastAmountText en attente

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

        // Fichier rempli entre-temps (autre process, Changed pas encore reçu) : l'ajout y est refusé.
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

        // USD retirée du fichier entre-temps : le déplacement y est refusé.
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

        // Rien n'a été écrit : USD revient, comme dans le fichier.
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
