using System.Globalization;
using xRate.Core.Board;
using xRate.Core.Currencies;
using xRate.Core.Helpers;
using xRate.Core.History;
using xRate.Presentation.Board;
using xRate.Presentation.Formatting;
using xRate.Presentation.Tests.Fakes;
using xRate.Presentation.ViewModels;

namespace xRate.Presentation.Tests.ViewModels;

/// <summary>
/// Puces Compare sous le graphe (docs/v2/RETOURS-TESTS.md §1.2) : une par devise affichée, nom accessible, aide,
/// lecture seule, devise temporaire promue en favorite.
/// </summary>
public sealed class CompareChipsTests : IDisposable
{
    private static readonly CurrencyCode Eur = CurrencyCode.Parse("EUR");

    private readonly IDisposable _culture = UserCulture.Override(CultureInfo.GetCultureInfo("en-US"));
    private readonly FakeBoardController _board = new(State("USD", "GBP", "JPY"));
    private readonly StubHistoryService _history = new();
    private readonly StubPreferences _preferences = new();
    private readonly FakeHistoryRangeService _ranges = new();
    private readonly TimerTimeProvider _clock = new(new DateTimeOffset(2026, 11, 30, 12, 0, 0, TimeSpan.Zero));

    public CompareChipsTests()
    {
        foreach (var code in new[] { "USD", "GBP", "JPY", "BRL" })
        {
            _history.Add("EUR", code, HistoryRange.Month, 1.0, 1.1, 1.2);
        }
        _preferences.Current.IsChartCompare = true;
    }

    public void Dispose() => _culture.Dispose();

    /// <summary>Tableau EUR ; un code préfixé de « ~ » est une devise temporaire.</summary>
    private static BoardState State(params string[] codes) => new(
        Eur, "1", 1, AmountDriver.Source,
        codes.Select(c => new FavoriteQuote(StubCurrencyCatalog.Info(c.TrimStart('~'), c.TrimStart('~')), null, null, null, null)
        {
            IsTemporary = c.StartsWith('~'),
        }).ToArray(),
        null, null);

    private async Task<ChartViewModel> LoadedAsync(ComparisonSession? session = null)
    {
        var vm = new ChartViewModel(_board, _history, _preferences, _preferences.UpdateAsync, new ImmediateDispatcher(),
            _ranges, new FakeFileDialogs(), false, _clock, comparison: session);
        vm.Resize(300, 140);
        await vm.LoadAsync();
        return vm;
    }

    private static CompareChipViewModel Chip(ChartViewModel vm, string code) => vm.CompareChips.Single(c => c.Code == code);

    [Fact]
    public async Task OneChipPerCurrencyShown_SourceExcluded()
    {
        _board.Publish(State("~BRL", "EUR", "USD", "GBP"));
        using var vm = await LoadedAsync();

        Assert.Equal(["BRL", "USD", "GBP"], vm.CompareChips.Select(c => c.Code));
    }

    [Fact]
    public async Task AccessibleName_FollowsTheValueOfTheCurve()
    {
        using var vm = await LoadedAsync();

        var gbp = Chip(vm, "GBP");
        Assert.Equal(vm.Comparison.Series2.AccessibleName, gbp.AccessibleName);
        Assert.StartsWith("GBP" + ChartTextFormatter.SummarySeparator, gbp.AccessibleName, StringComparison.Ordinal);

        await gbp.ToggleCommand.ExecuteAsync(null);

        Assert.Equal("GBP", gbp.AccessibleName);
        Assert.Empty(gbp.HelpText);
    }

    [Fact]
    public async Task RemovedCurrency_ChipRemoved_AndDetached()
    {
        using var vm = await LoadedAsync();
        var jpy = Chip(vm, "JPY");

        _board.Publish(State("USD", "GBP"));

        Assert.DoesNotContain(jpy, vm.CompareChips);
        Assert.Null(jpy.Series);
    }

    [Fact]
    public async Task ReadOnlySession_ChipsShownButDisabled()
    {
        var session = new ComparisonSession(_preferences, null);
        using var vm = await LoadedAsync(session);

        Assert.True(vm.IsCompare);
        Assert.Equal(3, vm.CompareChips.Count);
        Assert.All(vm.CompareChips, c =>
        {
            Assert.True(c.IsActive);
            Assert.False(c.CanToggle);
            Assert.False(c.ToggleCommand.CanExecute(null));
        });
        Assert.False(vm.CanToggleCompare);
    }

    [Fact]
    public async Task TemporaryPromotedToFavorite_StaysOnWithAnExplicitChoice()
    {
        _preferences.Current.CompareSelection = ["USD"];
        _board.Publish(State("~BRL", "USD", "GBP"));
        using var vm = await LoadedAsync();
        Assert.Equal(["BRL", "USD"], vm.Comparison.Codes);

        _board.Publish(State("USD", "GBP", "BRL"));

        Assert.Equal(["USD", "BRL"], _preferences.Current.CompareSelection);
        Assert.Equal(["USD", "BRL"], vm.Comparison.Codes);
        Assert.True(Chip(vm, "BRL").IsActive);
    }

    [Fact]
    public async Task TemporaryTurnedOff_ThenClosed_ForgottenForTheSession()
    {
        _board.Publish(State("~BRL", "USD", "GBP"));
        using var vm = await LoadedAsync();
        await Chip(vm, "BRL").ToggleCommand.ExecuteAsync(null);
        Assert.False(Chip(vm, "BRL").IsActive);

        _board.Publish(State("USD", "GBP"));
        _board.Publish(State("~BRL", "USD", "GBP"));

        Assert.True(Chip(vm, "BRL").IsActive);
    }
}
