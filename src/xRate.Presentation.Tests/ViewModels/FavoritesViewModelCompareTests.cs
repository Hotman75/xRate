using System.Globalization;
using xRate.Core.Board;
using xRate.Core.Helpers;
using xRate.Core.Settings;
using xRate.Presentation.Board;
using xRate.Presentation.Tests.Fakes;
using xRate.Presentation.Text;
using xRate.Presentation.ViewModels;
using static xRate.Presentation.Tests.Fakes.BoardStates;

namespace xRate.Presentation.Tests.ViewModels;

/// <summary>
/// Pastilles de couleur des lignes en mode Compare (docs/v2/RETOURS-TESTS.md §1.2, D6) : rang de la courbe, non
/// interactives, indépendantes de la sélection.
/// </summary>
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

    /// <summary>Lignes ; un code préfixé de « ~ » est une devise temporaire.</summary>
    private static BoardState WithQuotes(params string[] codes) =>
        Default() with
        {
            Quotes = codes.Select((c, i) => Quote(c.TrimStart('~'), 10 + i, 1 + i) with { IsTemporary = c.StartsWith('~') }).ToList(),
        };

    private FavoriteRowViewModel Row(string code) => _vm.Rows.Single(r => r.Code.Value == code);

    private void CompareOn(List<string>? selection) => _preferences.ChangeExternally(p =>
    {
        p.IsChartCompare = true;
        p.CompareSelection = selection;
    });

    [Fact]
    public void OutsideCompareMode_NoDot()
    {
        Assert.False(_vm.IsCompareMode);
        Assert.All(_vm.Rows, r =>
        {
            Assert.False(r.IsCompareMode);
            Assert.Equal(0, r.CompareSlot);
        });
    }

    [Fact]
    public void CompareMode_NoChoice_FirstFourInListOrder()
    {
        CompareOn(null);

        Assert.True(_vm.IsCompareMode);
        Assert.Equal(1, Row("USD").CompareSlot);
        Assert.Equal(2, Row("GBP").CompareSlot);
        Assert.Equal(3, Row("JPY").CompareSlot);
        Assert.Equal(4, Row("CHF").CompareSlot);
        Assert.Equal(0, Row("CAD").CompareSlot);
    }

    [Fact]
    public void CompareMode_ExplicitChoice_RankAmongTheActiveCurves()
    {
        CompareOn(["JPY", "GBP"]);

        Assert.Equal(0, Row("USD").CompareSlot);
        Assert.Equal(1, Row("GBP").CompareSlot);
        Assert.Equal(2, Row("JPY").CompareSlot);
        Assert.Equal(0, Row("CHF").CompareSlot);
    }

    [Fact]
    public void SelectionChange_DoesNotMoveTheCurves()
    {
        CompareOn(["GBP"]);

        _board.Publish(_board.State with { Selected = Code("CHF") });

        Assert.Equal(1, Row("GBP").CompareSlot);
        Assert.Equal(0, Row("CHF").CompareSlot);
        Assert.Equal(0, Row("USD").CompareSlot);
    }

    [Fact]
    public void TemporaryRow_GetsItsSlot()
    {
        _board.Publish(WithQuotes("~BRL", "USD", "GBP") with { Selected = Code("USD") });

        CompareOn(["GBP"]);

        Assert.Equal(1, Row("BRL").CompareSlot);
        Assert.Equal(2, Row("GBP").CompareSlot);
        Assert.Equal(0, Row("USD").CompareSlot);
    }

    [Fact]
    public async Task SessionChange_FromTheChart_UpdatesTheDots()
    {
        CompareOn(null);
        CompareCandidate[] displayed = [.. _vm.Rows.Select(r => new CompareCandidate(r.Code.Value, false))];

        await _session.ToggleAsync(displayed, "GBP");

        Assert.Equal(["USD", "JPY", "CHF"], _preferences.Current.CompareSelection);
        Assert.Equal(0, Row("GBP").CompareSlot);
        Assert.Equal(2, Row("JPY").CompareSlot);
    }

    [Fact]
    public void ChartHidden_NoCompareMode()
    {
        CompareOn(["GBP"]);

        _preferences.ChangeExternally(p => p.ShowHistoryChart = false);

        Assert.False(_vm.IsCompareMode);
        Assert.Equal(0, Row("GBP").CompareSlot);
    }

    [Fact]
    public void OneCurrency_NoCompareMode()
    {
        CompareOn(["GBP"]);

        _board.Publish(WithQuotes("USD") with { Selected = Code("USD") });

        Assert.False(_vm.IsCompareMode);
    }

    [Fact]
    public void WithoutWriter_DotsStillShown()
    {
        using var vm = new FavoritesViewModel(_board, _copy, new FakeAnnouncer(), EnglishAppTexts.Instance, _preferences,
            new ImmediateDispatcher());
        vm.Apply(_board.State);

        CompareOn(["GBP"]);

        Assert.True(vm.IsCompareMode);
        Assert.Equal(1, vm.Rows.Single(r => r.Code.Value == "GBP").CompareSlot);
    }
}
