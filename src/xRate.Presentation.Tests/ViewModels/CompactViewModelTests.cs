using System.Globalization;
using xRate.Core.Charting;
using xRate.Core.Helpers;
using xRate.Presentation.Board;
using xRate.Presentation.Tests.Fakes;
using xRate.Presentation.Text;
using xRate.Presentation.ViewModels;
using xRate.Presentation.Windowing;
using static xRate.Presentation.Tests.Fakes.BoardStates;

namespace xRate.Presentation.Tests.ViewModels;

/// <summary>Compact window: shared board, vertical list with highlighted target, pin, copy, Expand / Close.</summary>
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

    private static string[] Codes(CompactViewModel vm) => [.. vm.Rows.Select(r => r.Code.Value)];

    private static string[] Targets(CompactViewModel vm) => [.. vm.Rows.Where(r => r.IsTarget).Select(r => r.Code.Value)];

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
        Assert.Equal(["USD", "GBP", "JPY"], Codes(vm));
        Assert.Same(vm.Rows[0], vm.Target);
        Assert.Equal(["USD"], Targets(vm));
        Assert.True(vm.HasFavorites);
        Assert.False(vm.IsEmpty);
    }

    [Fact]
    public void ClearText_EmptiesTheInput_AndHidesTheCross()
    {
        using var vm = Create();
        var changed = new List<string?>();
        vm.PropertyChanged += (_, e) => changed.Add(e.PropertyName);
        Assert.True(vm.HasText);

        vm.ClearText();

        Assert.Equal(string.Empty, vm.Text);
        Assert.False(vm.HasText);
        Assert.Contains(nameof(vm.HasText), changed);
        Assert.Equal(["SetSourceText:"], _board.Calls);
        Assert.Equal(Code("EUR"), vm.SourceCode);
    }

    [Fact]
    public void Target_IsSelectedFavorite_HighlightedInPlace()
    {
        using var vm = Create(Default("GBP"));

        Assert.Equal(Code("GBP"), vm.Target!.Code);
        Assert.Equal(["USD", "GBP", "JPY"], Codes(vm));
        Assert.Equal(["GBP"], Targets(vm));
        Assert.Same(vm.Rows[1], vm.Target);
    }

    [Fact]
    public void SelectionChange_MovesHighlight_KeepsRows()
    {
        using var vm = Create();
        var usd = vm.Rows[0];
        var gbp = vm.Rows[1];

        _board.Publish(Default("GBP"));

        Assert.Same(usd, vm.Rows[0]);
        Assert.Same(gbp, vm.Target);
        Assert.False(usd.IsTarget);
        Assert.True(gbp.IsTarget);
    }

    [Fact]
    public void NoFavorite_EmptyState()
    {
        using var vm = Create(Default() with { Quotes = [] });

        Assert.Null(vm.Target);
        Assert.Empty(vm.Rows);
        Assert.Equal(0, vm.RowCount);
        Assert.Equal(1, vm.VisibleRowCount);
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
    public void InputError_OneCurrency_ReservesTwoLines()
    {
        using var vm = Create(Default() with { Quotes = [Quote("USD", 110, 1.1)] });
        Assert.Equal(1, vm.VisibleRowCount);
        var changed = new List<string?>();
        vm.PropertyChanged += (_, e) => changed.Add(e.PropertyName);

        _board.Publish(Default() with
        {
            Quotes = [Quote("USD", 110, 1.1)],
            SourceText = "1e999", Amount = null, Error = "raw", ErrorKind = BoardInputError.AmountTooHigh,
        });

        Assert.True(vm.HasError);
        Assert.Equal(CompactLayout.ErrorRows, vm.VisibleRowCount);
        Assert.Contains(nameof(CompactViewModel.VisibleRowCount), changed);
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
    [InlineData(0)]
    [InlineData(1)]
    [InlineData(3)]
    [InlineData(40)]
    public void RowCountPreference_Ignored_EveryCurrencyListed(int rowCount)
    {
        _preferences.Current.Compact.RowCount = rowCount;

        using var vm = Create();

        Assert.Equal(3, vm.RowCount);
        Assert.Equal(["USD", "GBP", "JPY"], Codes(vm));
    }

    [Theory]
    [InlineData(1, 1)]
    [InlineData(5, 5)]
    [InlineData(6, 6)]
    [InlineData(7, 6)]
    [InlineData(17, 6)]
    public void VisibleRowCount_AllRowsUpToSix(int quoteCount, int expectedVisible)
    {
        var quotes = Enumerable.Range(0, quoteCount).Select(i => Quote(((char)('A' + i)) + "AA", i, 1.0)).ToList();

        using var vm = Create(Default() with { Quotes = quotes });

        Assert.Equal(quoteCount, vm.Rows.Count);
        Assert.Equal(quoteCount, vm.RowCount);
        Assert.Equal(expectedVisible, vm.VisibleRowCount);
        Assert.Equal("AAA", vm.Target!.Code.Value);
    }

    [Fact]
    public void Rows_FollowStateOrder_TemporariesFirst()
    {
        var temporary = Quote("CHF", 95, 0.95) with { IsTemporary = true };

        using var vm = Create(Default() with { Quotes = [temporary, Quote("USD", 110, 1.1), Quote("GBP", 85, 0.85)] });

        Assert.Equal(["CHF", "USD", "GBP"], Codes(vm));
        Assert.Equal(["CHF"], Targets(vm));
    }

    [Fact]
    public void RowCountChange_RaisesVisibleRowCount()
    {
        using var vm = Create();
        var changed = new List<string?>();
        vm.PropertyChanged += (_, e) => changed.Add(e.PropertyName);

        _board.Publish(Default() with { Quotes = [Quote("USD", 110, 1.1)] });

        Assert.Equal(1, vm.RowCount);
        Assert.Contains(nameof(CompactViewModel.VisibleRowCount), changed);
    }

    [Fact]
    public void PreferenceChange_DoesNotReprojectRows()
    {
        using var vm = Create();
        var rows = vm.Rows.ToArray();

        _preferences.ChangeExternally(p => p.Compact.RowCount = 1);

        Assert.Equal(rows, vm.Rows.ToArray());
        Assert.Equal(0, _preferences.UpdateCount);
    }

    [Fact]
    public void StateChange_UpdatesRowsInPlace()
    {
        using var vm = Create();
        var target = vm.Target;
        var gbp = vm.Rows[1];

        _board.Publish(Default() with { Amount = 200, Quotes = [Quote("USD", 220, 1.1), Quote("GBP", 170, 0.85)] });

        Assert.Same(target, vm.Target);
        Assert.Same(gbp, vm.Rows[1]);
        Assert.Equal("220,00", vm.Target!.AmountText);
        Assert.Equal("170,00", gbp.AmountText);
        Assert.Equal(2, vm.Rows.Count);
    }

    [Fact]
    public void StateReorder_MovesExistingRows()
    {
        using var vm = Create();
        var usd = vm.Rows[0];
        var jpy = vm.Rows[2];

        _board.Publish(Default() with { Quotes = [Quote("JPY", null, null), Quote("CAD", 150, 1.5), Quote("USD", 110, 1.1)] });

        Assert.Equal(["JPY", "CAD", "USD"], Codes(vm));
        Assert.Same(jpy, vm.Rows[0]);
        Assert.Same(usd, vm.Rows[2]);
    }

    [Fact]
    public void Row_ShowsChange_AndAccessibleName()
    {
        using var vm = Create();
        var usd = vm.Rows[0];
        var gbp = vm.Rows[1];
        var jpy = vm.Rows[2];

        Assert.Equal("0,4 %", usd.ChangeText.Replace(' ', ' ').Replace(' ', ' '));
        Assert.Equal(TrendDirection.Up, usd.Trend);
        Assert.Equal(TrendDirection.Down, gbp.Trend);
        Assert.StartsWith("110,00 USD, up 0,4", usd.AccessibleName.Replace(' ', ' ').Replace(' ', ' '));
        Assert.Equal(string.Empty, jpy.ChangeText);
        Assert.Equal("— JPY", jpy.AccessibleName);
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

        vm.Rows[1].CopyAmountCommand.Execute(null);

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
