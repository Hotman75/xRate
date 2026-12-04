using xRate.Core.Currencies;
using xRate.Core.Settings;
using xRate.Presentation.Abstractions;
using xRate.Presentation.Board;
using xRate.Presentation.Tests.Board;
using xRate.Presentation.Tests.Fakes;
using xRate.Presentation.Text;
using xRate.Presentation.ViewModels;
using static xRate.Presentation.Tests.Board.BoardTestContext;

namespace xRate.Presentation.Tests.ViewModels;

/// <summary>
/// Default pair v1 with a real board (EUR source; favorites USD, GBP, JPY, CHF; USD selected)
/// and a simulated settings.json (EUR -> USD).
/// </summary>
public sealed class DefaultPairViewModelTests : IDisposable
{
    private readonly BoardTestContext _ctx = new();
    private readonly FakeDefaultPairStore _store = new();
    private readonly FakeAnnouncer _announcer = new();
    private readonly BoardController _board;

    public DefaultPairViewModelTests() => _board = _ctx.Create();

    public void Dispose() => _ctx.Dispose();

    private DefaultPairViewModel Create() => new(_board, _store, _announcer, EnglishAppTexts.Instance);

    private static CurrencyCode[] Codes(BoardState state) => state.Quotes.Select(q => q.Currency.Code).ToArray();

    [Fact]
    public void Ctor_CurrentPairIsDefault_CommandsDisabled()
    {
        using var vm = Create();

        Assert.Equal(new DefaultPair(Eur, Usd), vm.Default);
        Assert.Equal(new DefaultPair(Eur, Usd), vm.CurrentPair);
        Assert.True(vm.IsCurrentPairDefault);
        Assert.False(vm.SetDefaultCommand.CanExecute(null));
        Assert.False(vm.ResetDefaultCommand.CanExecute(null));
        Assert.Equal(1, _store.LoadCount);
    }

    [Fact]
    public void SelectionChanged_NotDefault_CommandsEnabled()
    {
        using var vm = Create();
        int canExecuteChanged = 0;
        vm.SetDefaultCommand.CanExecuteChanged += (_, _) => canExecuteChanged++;

        _board.Select(Gbp);

        Assert.Equal(new DefaultPair(Eur, Gbp), vm.CurrentPair);
        Assert.False(vm.IsCurrentPairDefault);
        Assert.True(vm.SetDefaultCommand.CanExecute(null));
        Assert.True(vm.ResetDefaultCommand.CanExecute(null));
        Assert.True(canExecuteChanged > 0);
    }

    [Fact]
    public async Task SetDefault_SavesSourceAndSelectedFavorite_Announces()
    {
        using var vm = Create();
        _board.Select(Gbp);

        await vm.SetDefaultCommand.ExecuteAsync(null);

        Assert.Equal([new DefaultPair(Eur, Gbp)], _store.Saved);
        Assert.Equal(new DefaultPair(Eur, Gbp), vm.Default);
        Assert.True(vm.IsCurrentPairDefault);
        Assert.Equal("EUR to GBP saved as default pair", _announcer.Last);
        Assert.Equal([Usd, Gbp, Jpy, Chf], Codes(_board.State));
    }

    [Fact]
    public async Task SetDefault_WriteFails_NoAnnouncement_DefaultUnchanged()
    {
        using var vm = Create();
        _board.Select(Gbp);
        _store.SaveFailure = new IOException("locked");

        await vm.SetDefaultCommand.ExecuteAsync(null);

        Assert.Empty(_announcer.Messages);
        Assert.Equal(new DefaultPair(Eur, Usd), vm.Default);
        Assert.False(vm.IsCurrentPairDefault);
    }

    [Fact]
    public void Reset_AfterSourceChange_RestoresSourceAndSelection_WithoutWriting()
    {
        using var vm = Create();
        _board.SetSource(Gbp); // GBP becomes the source, EUR takes its place among the favorites
        Assert.False(vm.IsCurrentPairDefault);

        vm.ResetDefaultCommand.Execute(null);

        Assert.Equal(Eur, _board.State.Source);
        Assert.Equal(Usd, _board.State.Selected);
        Assert.Equal([Usd, Gbp, Jpy, Chf], Codes(_board.State));
        Assert.True(vm.IsCurrentPairDefault);
        Assert.Empty(_store.Saved);
        Assert.Equal("Back to default pair, EUR to USD", _announcer.Last);
    }

    [Fact]
    public void Reset_SelectionOnly_SelectsDefaultTarget()
    {
        using var vm = Create();
        _board.Select(Jpy);

        vm.ResetDefaultCommand.Execute(null);

        Assert.Equal(Usd, _board.State.Selected);
        Assert.True(vm.IsCurrentPairDefault);
    }

    [Fact]
    public void Reset_PinnedRow_SourceDrivesAgain()
    {
        using var vm = Create();
        _board.Select(Gbp);
        Assert.True(_board.SetRowText(Gbp, "10"));
        Assert.False(_board.State.Driver.IsSource);

        vm.ResetDefaultCommand.Execute(null);

        Assert.True(_board.State.Driver.IsSource);
        Assert.Equal(Usd, _board.State.Selected);
    }

    [Fact]
    public void Reset_DefaultTargetNotAFavorite_AddedAndSelected_Announces()
    {
        var cad = CurrencyCode.Parse("CAD");
        _store.Stored = new DefaultPair(Eur, cad);
        using var vm = Create();
        Assert.False(vm.IsCurrentPairDefault);

        vm.ResetDefaultCommand.Execute(null);

        Assert.Equal([Usd, Gbp, Jpy, Chf, cad], Codes(_board.State));
        Assert.Equal(cad, _board.State.Selected);
        Assert.True(vm.IsCurrentPairDefault);
        Assert.Empty(_store.Saved);
        Assert.Equal("Back to default pair, EUR to CAD", _announcer.Last);
    }

    [Fact]
    public void Reset_DefaultTargetNotAFavorite_FavoritesFull_AnnouncesMessage()
    {
        var board = new FakeBoardController(BoardStates.Default()) { AddFavoriteResult = AddFavoriteResult.LimitReached };
        _store.Stored = new DefaultPair(Eur, CurrencyCode.Parse("CAD"));
        using var vm = new DefaultPairViewModel(board, _store, _announcer, EnglishAppTexts.Instance);

        vm.ResetDefaultCommand.Execute(null);

        Assert.Contains("AddFavorite:CAD", board.Calls);
        Assert.DoesNotContain("Select:CAD", board.Calls);
        Assert.False(vm.IsCurrentPairDefault);
        Assert.Equal(["Can't restore the default pair: favorites are full"], _announcer.Messages);
    }

    [Fact]
    public async Task SetDefault_UnexpectedFailure_Caught_NoAnnouncement_Reloaded()
    {
        using var vm = Create();
        _board.Select(Gbp);
        _store.SaveFailure = new InvalidOperationException("boom");
        int loads = _store.LoadCount;

        await vm.SetDefaultCommand.ExecuteAsync(null);

        Assert.Empty(_announcer.Messages);
        Assert.True(_store.LoadCount > loads);
        Assert.Equal(new DefaultPair(Eur, Usd), vm.Default);
    }

    [Fact]
    public void Reload_ReadsFileAgain_StatusUpdated()
    {
        using var vm = Create();

        _store.Stored = new DefaultPair(Eur, Gbp); // rewritten by the extension
        vm.Reload();

        Assert.Equal(2, _store.LoadCount);
        Assert.Equal(new DefaultPair(Eur, Gbp), vm.Default);
        Assert.False(vm.IsCurrentPairDefault);
    }

    [Fact]
    public void NoFavorite_NoCurrentPair_SetDisabled()
    {
        var board = new FakeBoardController(); // EUR without a favorite
        using var vm = new DefaultPairViewModel(board, _store, _announcer, EnglishAppTexts.Instance);

        Assert.Null(vm.CurrentPair);
        Assert.False(vm.IsCurrentPairDefault);
        Assert.False(vm.SetDefaultCommand.CanExecute(null));
        Assert.True(vm.ResetDefaultCommand.CanExecute(null));
    }

    [Fact]
    public void Dispose_StopsFollowingBoard()
    {
        var vm = Create();
        vm.Dispose();

        _board.Select(Gbp);

        Assert.True(vm.IsCurrentPairDefault);
    }

    [Fact]
    public void Ctor_DoesNotWriteSettings()
    {
        using var vm = Create();
        vm.Reload();

        Assert.Empty(_store.Saved);
    }
}
