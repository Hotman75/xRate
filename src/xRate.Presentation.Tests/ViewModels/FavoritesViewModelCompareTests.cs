using System.Globalization;
using xRate.Core.Board;
using xRate.Core.Helpers;
using xRate.Presentation.Board;
using xRate.Presentation.Tests.Fakes;
using xRate.Presentation.Text;
using xRate.Presentation.ViewModels;
using static xRate.Presentation.Tests.Fakes.BoardStates;

namespace xRate.Presentation.Tests.ViewModels;

/// <summary>Phase 11 §3.4 : pastilles Compare des favorites (emplacements, sélection verrouillée, limite de 4).</summary>
public sealed class FavoritesViewModelCompareTests : IDisposable
{
    private readonly IDisposable _culture = UserCulture.Override(CultureInfo.GetCultureInfo("en-US"));
    private readonly StubPreferences _preferences = new();
    private readonly FakeBoardController _board = new(WithQuotes("USD", "GBP", "JPY", "CHF", "CAD") with { Selected = Code("USD") });
    private readonly CopyFeedbackViewModel _copy;
    private readonly ComparisonSession _session;
    private readonly FavoritesViewModel _vm;

    public FavoritesViewModelCompareTests()
    {
        var clock = new TimerTimeProvider(new DateTimeOffset(2026, 11, 30, 12, 0, 0, TimeSpan.Zero));
        _copy = new CopyFeedbackViewModel(new FakeClipboard(), EnglishAppTexts.Instance, new FakeAnnouncer(), new ImmediateDispatcher(), clock);
        _session = new ComparisonSession(_preferences, _preferences.UpdateAsync);
        _vm = new FavoritesViewModel(_board, _copy, new FakeAnnouncer(), EnglishAppTexts.Instance, _preferences,
            new ImmediateDispatcher(), _session);
        _vm.Apply(_board.State);
        _board.StateChanged += (_, _) => _vm.Apply(_board.State);
    }

    public void Dispose()
    {
        _vm.Dispose();
        _copy.Dispose();
        _culture.Dispose();
    }

    private static BoardState WithQuotes(params string[] codes) =>
        Default() with { Quotes = codes.Select((c, i) => Quote(c, 10 + i, 1 + i)).ToList() };

    private FavoriteRowViewModel Row(string code) => _vm.Rows.Single(r => r.Code.Value == code);

    private void CompareOn(params string[] compared) => _preferences.ChangeExternally(p =>
    {
        p.IsChartCompare = true;
        p.ComparedFavorites = [.. compared];
    });

    [Fact]
    public void OutsideCompareMode_NoDot()
    {
        Assert.False(_vm.IsCompareMode);
        Assert.All(_vm.Rows, r =>
        {
            Assert.False(r.IsCompareMode);
            Assert.Equal(0, r.CompareSlot);
            Assert.False(r.CanToggleCompare);
            Assert.False(r.ToggleCompareCommand.CanExecute(null));
        });
    }

    [Fact]
    public void CompareMode_SlotsFollowTheSeries()
    {
        CompareOn("JPY", "GBP");

        Assert.True(_vm.IsCompareMode);
        Assert.Equal(1, Row("USD").CompareSlot);
        Assert.Equal(2, Row("JPY").CompareSlot);
        Assert.Equal(3, Row("GBP").CompareSlot);
        Assert.Equal(0, Row("CHF").CompareSlot);
        Assert.True(Row("JPY").IsCompared);
        Assert.False(Row("CHF").IsCompared);
        Assert.Equal("Remove from comparison", Row("JPY").CompareMenuText);
        Assert.Equal("Add to comparison", Row("CHF").CompareMenuText);
        Assert.Equal("Compare CHF", Row("CHF").CompareToggleName);
    }

    [Fact]
    public void SelectedFavorite_IsLocked()
    {
        CompareOn("GBP");

        var usd = Row("USD");
        Assert.True(usd.IsCompareLocked);
        Assert.False(usd.CanToggleCompare);
        Assert.False(usd.ToggleCompareCommand.CanExecute(null));
    }

    [Fact]
    public void LimitOfFour_DisablesTheOtherDots()
    {
        CompareOn("GBP", "JPY", "CHF");

        var cad = Row("CAD");
        Assert.Equal(0, cad.CompareSlot);
        Assert.True(cad.IsCompareLimitReached);
        Assert.False(cad.CanToggleCompare);
        Assert.NotEmpty(cad.CompareLimitText);
        Assert.True(Row("GBP").CanToggleCompare); // A compared series can still be removed.
        Assert.False(Row("GBP").IsCompareLimitReached);
    }

    [Fact]
    public async Task ToggleCompare_WritesThePreferences()
    {
        CompareOn("GBP");

        await Row("CHF").ToggleCompareCommand.ExecuteAsync(null);

        Assert.Equal(["GBP", "CHF"], _preferences.Current.ComparedFavorites);
        Assert.Equal(3, Row("CHF").CompareSlot);

        await Row("GBP").ToggleCompareCommand.ExecuteAsync(null);

        Assert.Equal(["CHF"], _preferences.Current.ComparedFavorites);
        Assert.Equal(0, Row("GBP").CompareSlot);
        Assert.Equal(2, Row("CHF").CompareSlot);
    }

    [Fact]
    public async Task SessionChange_FromTheChart_UpdatesTheDots()
    {
        await _session.SetCompareAsync(true, ["USD", "GBP", "JPY", "CHF", "CAD"], "USD");

        Assert.True(_vm.IsCompareMode);
        Assert.Equal(2, Row("GBP").CompareSlot);
        Assert.Equal(3, Row("JPY").CompareSlot);
    }

    [Fact]
    public void ChartHidden_NoCompareMode()
    {
        CompareOn("GBP");

        _preferences.ChangeExternally(p => p.ShowHistoryChart = false);

        Assert.False(_vm.IsCompareMode);
        Assert.Equal(0, Row("USD").CompareSlot);
    }

    [Fact]
    public void SelectionChange_MovesTheLock()
    {
        CompareOn("GBP");

        _board.Publish(_board.State with { Selected = Code("GBP") });

        Assert.True(Row("GBP").IsCompareLocked);
        Assert.Equal(0, Row("USD").CompareSlot);
    }

    [Fact]
    public void OneFavorite_NoCompareMode()
    {
        CompareOn("GBP");

        _board.Publish(WithQuotes("USD") with { Selected = Code("USD") });

        Assert.False(_vm.IsCompareMode);
    }

    [Fact]
    public void WithoutWriter_DotsShownButDisabled()
    {
        using var vm = new FavoritesViewModel(_board, _copy, new FakeAnnouncer(), EnglishAppTexts.Instance, _preferences,
            new ImmediateDispatcher());
        vm.Apply(_board.State);

        CompareOn("GBP");

        Assert.True(vm.IsCompareMode);
        Assert.All(vm.Rows, r => Assert.False(r.CanToggleCompare));
    }
}
