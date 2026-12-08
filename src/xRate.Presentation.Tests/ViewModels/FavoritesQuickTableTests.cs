using System.Globalization;
using xRate.Core.Helpers;
using xRate.Presentation.Board;
using xRate.Presentation.Tests.Fakes;
using xRate.Presentation.Text;
using xRate.Presentation.ViewModels;
using static xRate.Presentation.Tests.Fakes.BoardStates;

namespace xRate.Presentation.Tests.ViewModels;

/// <summary>"Quick table…" from a favorite row.</summary>
public sealed class FavoritesQuickTableTests : IDisposable
{
    private readonly IDisposable _culture;
    private readonly FakeBoardController _board = new(Default());
    private readonly CopyFeedbackViewModel _copy;
    private readonly FavoritesViewModel _vm;

    public FavoritesQuickTableTests()
    {
        _culture = UserCulture.Override(CultureInfo.GetCultureInfo("en-US"));
        var clock = new TimerTimeProvider(new DateTimeOffset(2026, 12, 1, 12, 0, 0, TimeSpan.Zero));
        _copy = new CopyFeedbackViewModel(new FakeClipboard(), EnglishAppTexts.Instance, new FakeAnnouncer(), new ImmediateDispatcher(), clock);
        _vm = new FavoritesViewModel(
            _board, _copy, new FakeAnnouncer(), EnglishAppTexts.Instance, new FakePreferencesService(), new ImmediateDispatcher());
        _vm.Apply(_board.State);
    }

    public void Dispose()
    {
        _vm.Dispose();
        _copy.Dispose();
        _culture.Dispose();
    }

    private FavoriteRowViewModel Row(string code) => _vm.Rows.Single(r => r.Code.Value == code);

    private void Show(BoardState state)
    {
        _board.Publish(state);
        _vm.Apply(state);
    }

    [Fact]
    public void QuickTableFor_SourceToRowAtTheRowRate()
    {
        var table = _vm.QuickTableFor(Row("GBP"));

        Assert.NotNull(table);
        Assert.Equal("EUR → GBP", table.ForwardHeader);
        Assert.Equal("1,000 EUR", table.Forward[3].FromText);
        Assert.Equal("850.00 GBP", table.Forward[3].ToText);
        Assert.Equal("GBP → EUR", table.ReverseHeader);
        Assert.Equal("11.76 EUR", table.Reverse[1].ToText);
        Assert.Equal("Quick table, EUR to GBP", table.AccessibleName);
    }

    [Fact]
    public void QuickTableFor_FollowsTheRowRate()
    {
        Show(Default() with { Quotes = [Quote("USD", 120, 1.2)] });

        var table = _vm.QuickTableFor(Row("USD"));

        Assert.NotNull(table);
        Assert.Equal("1.20 USD", table.Forward[0].ToText);
    }

    [Fact]
    public void QuickTableFor_FollowsTheSource()
    {
        Show(Default() with { Source = Code("CHF") });

        Assert.Equal("CHF → USD", _vm.QuickTableFor(Row("USD"))?.ForwardHeader);
    }

    [Fact]
    public void QuickTableFor_RowWithoutRate_Null() => Assert.Null(_vm.QuickTableFor(Row("JPY")));

    [Fact]
    public void QuickTableFor_UnknownRow_Null()
    {
        var stale = Row("GBP");
        Show(Default() with { Quotes = [Default().Quotes[0]] });

        Assert.Null(_vm.QuickTableFor(stale));
    }

    [Fact]
    public void QuickTableFor_Null_Throws() =>
        Assert.Throws<ArgumentNullException>(() => _vm.QuickTableFor(null!));
}
