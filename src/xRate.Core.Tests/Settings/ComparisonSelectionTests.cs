using xRate.Core.Settings;

namespace xRate.Core.Tests.Settings;

/// <summary>Phase 11 (§3.4) : séries du mode Compare (sélection = série 1, 4 séries au plus, préremplissage).</summary>
public sealed class ComparisonSelectionTests
{
    private static readonly string[] Favorites = ["USD", "GBP", "JPY", "CHF", "XAU", "CAD"];

    [Fact]
    public void Resolve_SelectedFirst_ThenComparedInStoredOrder()
    {
        Assert.Equal(["USD", "JPY", "GBP"], ComparisonSelection.Resolve(Favorites, "USD", ["JPY", "GBP"]));
    }

    [Fact]
    public void Resolve_SkipsSelectedUnknownAndDuplicates_CaseIgnored()
    {
        Assert.Equal(
            ["GBP", "USD", "CHF"],
            ComparisonSelection.Resolve(Favorites, "gbp", ["GBP", "usd", "ZZZ", " Usd ", "", "chf"]));
    }

    [Fact]
    public void Resolve_AtMostFourSeries()
    {
        var series = ComparisonSelection.Resolve(Favorites, "USD", ["GBP", "JPY", "CHF", "XAU", "CAD"]);

        Assert.Equal(ComparisonSelection.MaxSeries, series.Count);
        Assert.Equal(["USD", "GBP", "JPY", "CHF"], series);
    }

    [Fact]
    public void Resolve_SelectionNotAFavorite_UsesTheFirstFavorite()
    {
        Assert.Equal(["USD", "JPY"], ComparisonSelection.Resolve(Favorites, "EUR", ["JPY"]));
        Assert.Equal(["USD"], ComparisonSelection.Resolve(Favorites, null, null));
    }

    [Fact]
    public void Resolve_NoFavorites_IsEmpty()
    {
        Assert.Empty(ComparisonSelection.Resolve([], "USD", ["GBP"]));
        Assert.Null(ComparisonSelection.EffectiveSelection([], "USD"));
    }

    [Fact]
    public void CanAdd_FalseAtFourSeries()
    {
        Assert.True(ComparisonSelection.CanAdd(Favorites, "USD", ["GBP", "JPY"]));
        Assert.False(ComparisonSelection.CanAdd(Favorites, "USD", ["GBP", "JPY", "CHF"]));
    }

    [Fact]
    public void IsCompared_OnlyForSeries2To4()
    {
        string[] compared = ["GBP", "JPY", "CHF", "XAU"];

        Assert.True(ComparisonSelection.IsCompared(Favorites, "USD", compared, "jpy"));
        Assert.False(ComparisonSelection.IsCompared(Favorites, "USD", compared, "USD")); // series 1
        Assert.False(ComparisonSelection.IsCompared(Favorites, "USD", compared, "XAU")); // beyond 4
        Assert.False(ComparisonSelection.IsCompared(Favorites, "USD", compared, null));
    }

    [Fact]
    public void Toggle_AddsThenRemoves()
    {
        var added = ComparisonSelection.Toggle(Favorites, "USD", ["GBP"], "jpy");
        Assert.Equal(["GBP", "JPY"], added);

        var removed = ComparisonSelection.Toggle(Favorites, "USD", added, "GBP");
        Assert.Equal(["JPY"], removed);
    }

    [Fact]
    public void Toggle_SelectedFavorite_IsLocked()
    {
        Assert.Equal(["GBP"], ComparisonSelection.Toggle(Favorites, "USD", ["GBP"], "USD"));
    }

    [Fact]
    public void Toggle_NotAFavorite_LeavesACleanedCopy()
    {
        Assert.Equal(["GBP"], ComparisonSelection.Toggle(Favorites, "USD", ["GBP", "ZZZ", "gbp"], "EUR"));
    }

    [Fact]
    public void Toggle_BeyondFourSeries_IsRefused()
    {
        Assert.Equal(["GBP", "JPY", "CHF"], ComparisonSelection.Toggle(Favorites, "USD", ["GBP", "JPY", "CHF"], "XAU"));
    }

    [Fact]
    public void Toggle_NeverModifiesItsInput_AndKeepsAtMostFourCodes()
    {
        string[] compared = ["GBP", "JPY", "CHF", "XAU", "CAD"];

        var result = ComparisonSelection.Toggle(Favorites, "USD", compared, "CAD");

        Assert.Equal(["GBP", "JPY", "CHF", "XAU", "CAD"], compared);
        Assert.True(result.Count <= ComparisonSelection.MaxSeries);
    }

    [Fact]
    public void Toggle_StoredSelection_IsKeptForLater()
    {
        // GBP was compared, then became the selected favorite: kept in the list, shown again after a reselection.
        var result = ComparisonSelection.Toggle(Favorites, "GBP", ["GBP", "JPY"], "CHF");

        Assert.Equal(["GBP", "JPY", "CHF"], result);
        Assert.Equal(["USD", "GBP", "JPY", "CHF"], ComparisonSelection.Resolve(Favorites, "USD", result));
    }

    [Theory]
    [InlineData("USD", new[] { "GBP", "JPY" })]
    [InlineData("CHF", new[] { "XAU", "CAD" })]
    [InlineData("XAU", new[] { "CAD", "USD" })]
    [InlineData("CAD", new[] { "USD", "GBP" })]
    [InlineData(null, new[] { "GBP", "JPY" })]
    public void Prefill_TwoFollowingFavorites_WrappingAround(string? selected, string[] expected)
    {
        Assert.Equal(expected, ComparisonSelection.Prefill(Favorites, selected));
    }

    [Fact]
    public void Prefill_FewFavorites()
    {
        Assert.Equal(["GBP"], ComparisonSelection.Prefill(["USD", "GBP"], "USD"));
        Assert.Empty(ComparisonSelection.Prefill(["USD"], "USD"));
        Assert.Empty(ComparisonSelection.Prefill([], null));
    }
}
