using System.Globalization;
using xRate.Core.Helpers;
using xRate.Presentation.Board;
using xRate.Presentation.Tests.Fakes;
using xRate.Presentation.Text;
using xRate.Presentation.ViewModels;
using static xRate.Presentation.Tests.Fakes.BoardStates;

namespace xRate.Presentation.Tests.ViewModels;

/// <summary>Compact window: shared board, target line, other rows, pin, copy, Expand / Close.</summary>
public sealed class CompactViewModelTests : IDisposable
{
    private readonly IDisposable _culture = UserCulture.Override(CultureInfo.GetCultureInfo("fr-FR"));
    private readonly StubPreferences _preferences = new();
    private readonly FakeClipboard _clipboard = new();
    private readonly FakeAnnouncer _announcer = new();
    private readonly ImmediateDispatcher _dispatcher = new();
    private readonly CopyFeedbackViewModel _copy;
    private readonly List<string> _actions = [];
    private FakeBoardController _board = new(Default());

    public CompactViewModelTests()
    {
        _copy = new CopyFeedbackViewModel(
            _clipboard, EnglishAppTexts.Instance, _announcer, _dispatcher,
            new TimerTimeProvider(new DateTimeOffset(2026, 6, 15, 12, 0, 0, TimeSpan.Zero)));
    }

    public void Dispose()
    {
        _copy.Dispose();
        _culture.Dispose();
    }

    private CompactViewModel Create(BoardState? state = null)
    {
        if (state is not null) _board = new FakeBoardController(state);
        return new CompactViewModel(
            _board, _copy, EnglishAppTexts.Instance, _preferences, _preferences.UpdateAsync, _dispatcher,
            () => _actions.Add("Expand"), () => _actions.Add("Close"));
    }

    private static string[] Codes(CompactViewModel vm) => [.. vm.OtherRows.Select(r => r.Code.Value)];

    [Fact]
    public void Projects_SourceAndTarget_FirstFavoriteWithoutSelection()
    {
        using var vm = Create();

        Assert.Equal(Code("EUR"), vm.SourceCode);
        Assert.Equal("100", vm.Text);
        Assert.Equal("Amount in EUR", vm.AmountLabel);
        Assert.Equal(Code("USD"), vm.Target!.Code);
        Assert.True(vm.Target.IsTarget);
        Assert.Equal("110,00", vm.Target.AmountText);
        Assert.Equal(["GBP", "JPY"], Codes(vm));
        Assert.True(vm.HasFavorites);
        Assert.False(vm.IsEmpty);
    }

    [Fact]
    public void Target_IsSelectedFavorite_OthersExcludeIt()
    {
        using var vm = Create(Default("GBP"));

        Assert.Equal(Code("GBP"), vm.Target!.Code);
        Assert.Equal(["USD", "JPY"], Codes(vm));
    }

    [Fact]
    public void NoFavorite_EmptyState()
    {
        using var vm = Create(Default() with { Quotes = [] });

        Assert.Null(vm.Target);
        Assert.Empty(vm.OtherRows);
        Assert.True(vm.IsEmpty);
        Assert.False(vm.HasFavorites);
        Assert.False(vm.CopyConvertedCommand.CanExecute(null));
        Assert.Equal(EnglishAppTexts.Instance.NoFavoritesTitle, vm.EmptyTitle);
    }

    [Fact]
    public void Typing_DrivesSharedBoard()
    {
        using var vm = Create();

        vm.UpdateText("2*50");

        Assert.Equal("2*50", vm.Text);
        Assert.Equal(["SetSourceText:2*50"], _board.Calls);
    }

    [Fact]
    public void InputError_SameMessageAsSourceCard()
    {
        using var vm = Create();

        _board.Publish(Default() with
        {
            SourceText = "1e999", Amount = null, Error = "raw", ErrorKind = BoardInputError.AmountTooHigh,
        });

        Assert.Equal(EnglishAppTexts.Instance.AmountTooHigh, vm.ErrorText);
        Assert.True(vm.HasError);
        Assert.Equal("1e999", vm.Text);
    }

    [Fact]
    public void PinnedRowDrives_InputShowsFormattedAmount()
    {
        using var vm = Create();

        _board.Publish(Default() with { Amount = 1234.5, Driver = AmountDriver.Row(Code("USD"), 1358) });

        Assert.Equal("1 234,50", vm.Text.Replace(' ', ' ').Replace(' ', ' '));
        Assert.Null(vm.ErrorText);
    }

    [Theory]
    [InlineData(1, 0)]
    [InlineData(2, 1)]
    [InlineData(3, 2)]
    [InlineData(12, 2)]
    [InlineData(0, 0)]
    [InlineData(40, 2)]
    public void RowCount_LimitsOtherRows(int rowCount, int expectedOthers)
    {
        _preferences.Current.Compact.RowCount = rowCount;

        using var vm = Create();

        Assert.Equal(Math.Clamp(rowCount, 1, 12), vm.RowCount);
        Assert.Equal(expectedOthers, vm.OtherRows.Count);
    }

    [Fact]
    public void RowCount_Twelve_ShowsElevenOthers()
    {
        _preferences.Current.Compact.RowCount = 12;
        var quotes = Enumerable.Range(0, 12).Select(i => Quote(((char)('A' + i)) + "AA", i, 1.0)).ToList();

        using var vm = Create(Default() with { Quotes = quotes });

        Assert.Equal("AAA", vm.Target!.Code.Value);
        Assert.Equal(11, vm.OtherRows.Count);
    }

    [Fact]
    public void RowCountChange_ReprojectsRows()
    {
        using var vm = Create();

        _preferences.ChangeExternally(p => p.Compact.RowCount = 1);

        Assert.Empty(vm.OtherRows);
        Assert.Equal(0, _preferences.UpdateCount);
    }

    [Fact]
    public void StateChange_UpdatesRowsInPlace()
    {
        using var vm = Create();
        var target = vm.Target;
        var gbp = vm.OtherRows[0];

        _board.Publish(Default() with { Amount = 200, Quotes = [Quote("USD", 220, 1.1), Quote("GBP", 170, 0.85)] });

        Assert.Same(target, vm.Target);
        Assert.Same(gbp, vm.OtherRows[0]);
        Assert.Equal("220,00", vm.Target!.AmountText);
        Assert.Equal("170,00", gbp.AmountText);
        Assert.Single(vm.OtherRows);
    }

    [Fact]
    public async Task TogglePin_WritesAlwaysOnTop()
    {
        using var vm = Create();
        Assert.True(vm.IsPinned);
        Assert.Equal("Unpin", vm.PinText);

        vm.TogglePinCommand.Execute(null);
        await vm.LastWrite;

        Assert.False(vm.IsPinned);
        Assert.Equal("Pin on top", vm.PinText);
        Assert.False(_preferences.Current.Compact.AlwaysOnTop);
        Assert.Equal(1, _preferences.UpdateCount);
    }

    [Fact]
    public async Task TogglePin_WriteFails_RevertsToStoredValue()
    {
        using var vm = Create();
        _preferences.UpdateFailure = new IOException("locked");

        vm.TogglePinCommand.Execute(null);
        await vm.LastWrite;

        Assert.True(vm.IsPinned);
    }

    [Fact]
    public void ExternalPinChange_Followed()
    {
        using var vm = Create();

        _preferences.ChangeExternally(p => p.Compact.AlwaysOnTop = false);

        Assert.False(vm.IsPinned);
    }

    [Fact]
    public void CopyConverted_CopiesTargetAmount_ShowsCopied()
    {
        using var vm = Create(Default() with { Quotes = [Quote("USD", 1371.13, 1.0969)] });

        vm.CopyConvertedCommand.Execute(null);

        Assert.Equal("1371,13", _clipboard.LastText);
        Assert.True(vm.CopyFeedback.IsVisible);
        Assert.Equal(["Copied"], _announcer.Messages);
    }

    [Fact]
    public void CopyConverted_DisabledWithoutAmount()
    {
        using var vm = Create(Default("JPY"));

        Assert.False(vm.CopyConvertedCommand.CanExecute(null));
        Assert.False(vm.Target!.CopyAmountCommand.CanExecute(null));
    }

    [Fact]
    public void RowCopy_CopiesRowAmount()
    {
        using var vm = Create();

        vm.OtherRows[0].CopyAmountCommand.Execute(null);

        Assert.Equal("85,00", _clipboard.LastText);
    }

    [Fact]
    public void ExpandAndClose_Delegate()
    {
        using var vm = Create();

        vm.ExpandCommand.Execute(null);
        vm.CloseCommand.Execute(null);

        Assert.Equal(["Expand", "Close"], _actions);
    }

    [Fact]
    public void ShellCtor_DelegatesToCoordinator()
    {
        var windows = new FakeShellWindows { IsMainVisible = false, IsCompactVisible = true };
        using var shell = new xRate.Presentation.Shell.ShellCoordinator(windows, _preferences, _dispatcher);
        using var vm = new CompactViewModel(
            _board, _copy, EnglishAppTexts.Instance, _preferences, _preferences.UpdateAsync, _dispatcher, shell);

        vm.ExpandCommand.Execute(null);
        Assert.True(windows.IsMainVisible);
        Assert.False(windows.IsCompactVisible);
    }

    [Fact]
    public void Dispose_StopsFollowingBoard()
    {
        var vm = Create();
        vm.Dispose();

        _board.Publish(Default() with { Quotes = [] });

        Assert.NotNull(vm.Target);
    }
}
