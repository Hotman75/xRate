using xRate.Core.History;
using xRate.Core.Hosting;

namespace xRate.Core.Tests.Hosting;

/// <summary>Phase 11 : options de démo --range=3m|max et --compare=A,B (captures Store, scène 11-compare).</summary>
public sealed class DemoProfileCompareTests
{
    [Theory]
    [InlineData("3m", HistoryRange.ThreeMonths)]
    [InlineData("3M", HistoryRange.ThreeMonths)]
    [InlineData("max", HistoryRange.Max)]
    [InlineData(" MAX ", HistoryRange.Max)]
    public void Range_NewValues(string text, HistoryRange expected)
    {
        Assert.True(DemoProfile.TryParseRange(text, out var range));
        Assert.Equal(expected, range);
        Assert.Equal(expected, DemoProfile.Create(range: range).ChartRange);
    }

    [Theory]
    [InlineData("3")]
    [InlineData("3months")]
    [InlineData("maximum")]
    public void Range_OtherSpellings_AreRejected(string text)
    {
        Assert.False(DemoProfile.TryParseRange(text, out _));
    }

    [Fact]
    public void Compare_Absent_NoComparison()
    {
        var p = DemoProfile.Create();

        Assert.Empty(p.ComparedFavorites);
        Assert.False(p.IsChartCompare);
        Assert.Empty(DemoProfile.Default.ComparedFavorites);
    }

    [Fact]
    public void TryParseCompare_SameSyntaxAsFavorites()
    {
        Assert.True(DemoProfile.TryParseCompare(" gbp, JPY ,gbp", out var codes));
        Assert.Equal(["GBP", "JPY"], codes);
        Assert.False(DemoProfile.TryParseCompare("GBP,ARS", out _));
        Assert.False(DemoProfile.TryParseCompare("", out _));
        Assert.False(DemoProfile.TryParseCompare(null, out _));
    }

    [Fact]
    public void Compare_KeepsFavoritesOnly_WithoutTheSelected()
    {
        // Seed: USD, GBP, JPY, CHF, XAU, USD selected; CAD is priced but not a favorite.
        var p = DemoProfile.Create(compare: ["USD", "GBP", "CAD", "JPY"]);

        Assert.Equal(["GBP", "JPY"], p.ComparedFavorites);
        Assert.True(p.IsChartCompare);
    }

    [Fact]
    public void Compare_AtMostThreeComparedSeries()
    {
        var p = DemoProfile.Create(compare: ["GBP", "JPY", "CHF", "XAU"]);

        Assert.Equal(["GBP", "JPY", "CHF"], p.ComparedFavorites);
    }

    [Fact]
    public void Compare_InvalidCode_RejectsTheWholeList()
    {
        Assert.Empty(DemoProfile.Create(compare: ["GBP", "ARS"]).ComparedFavorites);
    }

    [Fact]
    public void Compare_FollowsTheFinalFavoritesAndSelection()
    {
        var p = DemoProfile.Create(source: "USD", favorites: ["EUR", "GBP", "JPY"], selected: "GBP", compare: ["GBP", "EUR", "USD"]);

        Assert.Equal(["EUR"], p.ComparedFavorites);
    }

    [Fact]
    public void Compare_NoneLeft_NotInCompareMode()
    {
        var p = DemoProfile.Create(compare: ["USD"]);

        Assert.Empty(p.ComparedFavorites);
        Assert.False(p.IsChartCompare);
    }

    [Fact]
    public void Equality_IncludesTheComparison()
    {
        Assert.Equal(DemoProfile.Create(compare: ["gbp"]), DemoProfile.Create(compare: ["GBP"]));
        Assert.Equal(DemoProfile.Create(compare: ["gbp"]).GetHashCode(), DemoProfile.Create(compare: ["GBP"]).GetHashCode());
        Assert.NotEqual(DemoProfile.Create(compare: ["GBP"]), DemoProfile.Create(compare: ["JPY"]));
        Assert.NotEqual(DemoProfile.Create(compare: ["GBP"]), DemoProfile.Create());
    }

    [Fact]
    public void Seed_AppliesTheComparison()
    {
        var p = DemoPreferencesSeed.Create(onboardingCompleted: true, DemoProfile.Create(range: HistoryRange.Max, compare: ["JPY", "GBP"]));

        Assert.True(p.IsChartCompare);
        // Selected favorite (USD) first, then the compared ones: the curves are those currencies, in list order.
        Assert.Equal(["USD", "JPY", "GBP"], p.CompareSelection);
        Assert.Equal(HistoryRange.Max, p.ChartRange);
    }

    [Fact]
    public void Seed_WithoutProfileOrComparison_CompareOff()
    {
        var fixedSeed = DemoPreferencesSeed.Create();
        var noCompare = DemoPreferencesSeed.Create(onboardingCompleted: true, DemoProfile.Create(range: HistoryRange.ThreeMonths));

        Assert.False(fixedSeed.IsChartCompare);
        Assert.Null(fixedSeed.CompareSelection);
        Assert.False(noCompare.IsChartCompare);
        Assert.Null(noCompare.CompareSelection);
        Assert.Equal(HistoryRange.ThreeMonths, noCompare.ChartRange);
    }

    [Fact]
    public void Seed_ReturnsAnIndependentList()
    {
        var profile = DemoProfile.Create(compare: ["GBP"]);
        var p = DemoPreferencesSeed.Create(onboardingCompleted: true, profile);

        p.CompareSelection!.Add("JPY");

        Assert.Equal(["GBP"], profile.ComparedFavorites);
    }
}
