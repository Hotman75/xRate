using System.Globalization;
using xRate.Core.Helpers;
using xRate.Presentation.Board;
using xRate.Presentation.Tests.Fakes;
using xRate.Presentation.Text;
using xRate.Presentation.ViewModels;
using static xRate.Presentation.Tests.Fakes.BoardStates;

namespace xRate.Presentation.Tests.ViewModels;

/// <summary>Result of a typed calculation, in the source card and in the compact window.</summary>
public sealed class ComputedAmountTests : IDisposable
{
    private static readonly BoardState Computed = Default() with { SourceText = "120+35*2", Amount = 190, IsComputed = true };

    private static readonly BoardState MultiCurrency = Computed with { Query = new BoardQuerySummary([], 190, Code("EUR"), null) };

    private readonly IDisposable _culture = UserCulture.Override(CultureInfo.GetCultureInfo("fr-FR"));
    private readonly StubPreferences _preferences = new();
    private readonly ImmediateDispatcher _dispatcher = new();
    private readonly CopyFeedbackViewModel _copy;

    public ComputedAmountTests()
    {
        _copy = new CopyFeedbackViewModel(
            new FakeClipboard(), EnglishAppTexts.Instance, new FakeAnnouncer(), _dispatcher,
            new TimerTimeProvider(new DateTimeOffset(2026, 6, 15, 12, 0, 0, TimeSpan.Zero)));
    }

    public void Dispose()
    {
        _copy.Dispose();
        _culture.Dispose();
    }

    private SourceCardViewModel Card(BoardState state)
    {
        var vm = new SourceCardViewModel(new FakeBoardController(state), _copy, EnglishAppTexts.Instance);
        vm.Apply(state);
        return vm;
    }

    private CompactViewModel Compact(FakeBoardController board) => new(
        board, _copy, EnglishAppTexts.Instance, _preferences, _preferences.UpdateAsync, _dispatcher, () => { }, () => { });

    [Fact]
    public void Card_Calculation_ShowsResult_ThenNothingForAPlainNumber()
    {
        var vm = Card(Computed);
        Assert.Equal("= 190,00", vm.ComputedAmountText);
        Assert.Equal("Result: 190,00 EUR", vm.ComputedAmountLabel);

        vm.Apply(Default());
        Assert.Equal(string.Empty, vm.ComputedAmountText);
        Assert.Equal(string.Empty, vm.ComputedAmountLabel);
    }

    [Fact]
    public void Card_MultiCurrency_LeavesItToTheBreakdown() =>
        Assert.Equal(string.Empty, Card(MultiCurrency).ComputedAmountText);

    [Fact]
    public void Compact_Calculation_ShowsResult_ThenNothingForAPlainNumber()
    {
        var board = new FakeBoardController(Computed);
        using var vm = Compact(board);
        Assert.Equal("= 190,00", vm.ComputedAmountText);
        Assert.Equal("Result: 190,00 EUR", vm.ComputedAmountLabel);

        board.Publish(Default());
        Assert.Equal(string.Empty, vm.ComputedAmountText);
    }

    [Fact]
    public void Compact_MultiCurrency_ShowsTotal()
    {
        using var vm = Compact(new FakeBoardController(MultiCurrency));
        Assert.Equal("= 190,00", vm.ComputedAmountText);
    }
}
