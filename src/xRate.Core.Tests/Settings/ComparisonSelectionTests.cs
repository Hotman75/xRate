using xRate.Core.Settings;

namespace xRate.Core.Tests.Settings;

/// <summary>Règles de Compare (docs/v2/RETOURS-TESTS.md §1.2) : voulues, actives, bascule, refus, réconciliation.</summary>
public sealed class ComparisonSelectionTests
{
    private static CompareCandidate F(string code) => new(code, IsTemporary: false);

    private static CompareCandidate T(string code) => new(code, IsTemporary: true);

    private static ComparisonChoice Choice(IReadOnlyList<string>? favorites = null, params string[] temporariesOff) =>
        new(favorites, temporariesOff);

    private static readonly CompareCandidate[] FiveFavorites = [F("USD"), F("GBP"), F("JPY"), F("CHF"), F("CAD")];

    // ---------- Resolve ----------

    [Fact]
    public void NoChoice_FirstFourInListOrder()
    {
        Assert.Equal(["USD", "GBP", "JPY", "CHF"], ComparisonSelection.Resolve(FiveFavorites, ComparisonChoice.Default));
    }

    [Fact]
    public void NoChoice_FewerThanFour_AllShown()
    {
        Assert.Equal(["USD", "GBP"], ComparisonSelection.Resolve([F("USD"), F("GBP")], ComparisonChoice.Default));
        Assert.Empty(ComparisonSelection.Resolve([], ComparisonChoice.Default));
    }

    [Fact]
    public void NoChoice_TemporaryAddedOnTop_EntersTheChart()
    {
        CompareCandidate[] displayed = [T("BRL"), .. FiveFavorites];

        Assert.Equal(["BRL", "USD", "GBP", "JPY"], ComparisonSelection.Resolve(displayed, ComparisonChoice.Default));
    }

    [Fact]
    public void ExplicitChoice_KeepsListOrder_CaseIgnored()
    {
        var choice = Choice(["chf", " gbp "]);

        Assert.Equal(["GBP", "CHF"], ComparisonSelection.Resolve(FiveFavorites, choice));
    }

    [Fact]
    public void ExplicitChoice_TemporariesStayWanted_UnlessTurnedOff()
    {
        CompareCandidate[] displayed = [T("BRL"), T("MXN"), .. FiveFavorites];

        Assert.Equal(["BRL", "MXN", "GBP"], ComparisonSelection.Resolve(displayed, Choice(["GBP"])));
        Assert.Equal(["BRL", "GBP"], ComparisonSelection.Resolve(displayed, Choice(["GBP"], "mxn")));
    }

    [Fact]
    public void NothingWanted_FallsBackToTheFirstFour()
    {
        CompareCandidate[] displayed = [T("BRL"), .. FiveFavorites];
        var choice = Choice([], "BRL");

        Assert.True(ComparisonSelection.IsFallback(displayed, choice));
        Assert.Equal(["BRL", "USD", "GBP", "JPY"], ComparisonSelection.Resolve(displayed, choice));
    }

    [Fact]
    public void Resolve_IgnoresDuplicatesAndBlankCodes()
    {
        CompareCandidate[] displayed = [F("USD"), F(" "), F("usd"), F("GBP")];

        Assert.Equal(["USD", "GBP"], ComparisonSelection.Resolve(displayed, ComparisonChoice.Default));
    }

    [Fact]
    public void IsWanted_FollowsTheRules()
    {
        Assert.True(ComparisonSelection.IsWanted(F("USD"), ComparisonChoice.Default));
        Assert.False(ComparisonSelection.IsWanted(F("USD"), Choice(["GBP"])));
        Assert.True(ComparisonSelection.IsWanted(T("BRL"), Choice([])));
        Assert.False(ComparisonSelection.IsWanted(T("BRL"), Choice(null, "BRL")));
    }

    // ---------- Toggle ----------

    [Fact]
    public void ToggleFavoriteOff_MaterializesTheActiveFavorites()
    {
        var next = ComparisonSelection.Toggle(FiveFavorites, ComparisonChoice.Default, "gbp");

        Assert.NotNull(next);
        Assert.Equal(["USD", "JPY", "CHF"], next.Favorites);
        // The favorite that overflowed (CAD) does not come in.
        Assert.Equal(["USD", "JPY", "CHF"], ComparisonSelection.Resolve(FiveFavorites, next));
    }

    [Fact]
    public void ToggleFavoriteOn_AddsItInListOrder()
    {
        var next = ComparisonSelection.Toggle(FiveFavorites, Choice(["JPY"]), "USD");

        Assert.NotNull(next);
        Assert.Equal(["USD", "JPY"], next.Favorites);
    }

    [Fact]
    public void ToggleFifthCurve_IsRefused()
    {
        Assert.Null(ComparisonSelection.Toggle(FiveFavorites, ComparisonChoice.Default, "CAD"));
    }

    [Fact]
    public void ToggleLastCurve_IsRefused()
    {
        Assert.Null(ComparisonSelection.Toggle(FiveFavorites, Choice(["JPY"]), "JPY"));
    }

    [Fact]
    public void ToggleUnknownCode_IsRefused()
    {
        Assert.Null(ComparisonSelection.Toggle(FiveFavorites, ComparisonChoice.Default, "BRL"));
        Assert.Null(ComparisonSelection.Toggle(FiveFavorites, ComparisonChoice.Default, null));
    }

    [Fact]
    public void ToggleTemporary_OnlyChangesTheTemporariesOff()
    {
        CompareCandidate[] displayed = [T("BRL"), F("USD"), F("GBP")];

        var off = ComparisonSelection.Toggle(displayed, ComparisonChoice.Default, "brl");
        Assert.NotNull(off);
        Assert.Null(off.Favorites);
        Assert.True(off.IsTemporaryOff("BRL"));
        Assert.Equal(["USD", "GBP"], ComparisonSelection.Resolve(displayed, off));

        var on = ComparisonSelection.Toggle(displayed, off, "BRL");
        Assert.NotNull(on);
        Assert.Null(on.Favorites);
        Assert.Empty(on.TemporariesOff);
    }

    [Fact]
    public void ToggleTemporaryOff_NextWantedComesIn()
    {
        CompareCandidate[] displayed = [T("BRL"), .. FiveFavorites];

        var next = ComparisonSelection.Toggle(displayed, ComparisonChoice.Default, "BRL");

        Assert.NotNull(next);
        Assert.Equal(["USD", "GBP", "JPY", "CHF"], ComparisonSelection.Resolve(displayed, next));
    }

    [Fact]
    public void ToggleInFallback_KeepsTheOtherActiveCurves()
    {
        CompareCandidate[] displayed = [T("BRL"), F("USD"), F("GBP")];
        var choice = Choice([], "BRL");
        Assert.Equal(["BRL", "USD", "GBP"], ComparisonSelection.Resolve(displayed, choice));

        var next = ComparisonSelection.Toggle(displayed, choice, "USD");

        Assert.NotNull(next);
        Assert.Equal(["GBP"], next.Favorites);
        Assert.False(next.IsTemporaryOff("BRL"));
        Assert.Equal(["BRL", "GBP"], ComparisonSelection.Resolve(displayed, next));
    }

    [Fact]
    public void Toggle_NeverModifiesItsInputs()
    {
        var favorites = new List<string> { "USD", "GBP" };
        var off = new List<string> { "BRL" };
        var choice = new ComparisonChoice(favorites, off);
        CompareCandidate[] displayed = [T("BRL"), .. FiveFavorites];

        _ = ComparisonSelection.Toggle(displayed, choice, "JPY");
        _ = ComparisonSelection.Toggle(displayed, choice, "BRL");

        Assert.Equal(["USD", "GBP"], favorites);
        Assert.Equal(["BRL"], off);
    }

    [Fact]
    public void Toggle_ResultNeverExceedsFour()
    {
        CompareCandidate[] displayed = [.. FiveFavorites, F("XAU"), F("AUD")];
        var next = ComparisonSelection.Toggle(displayed, ComparisonChoice.Default, "USD");

        Assert.NotNull(next);
        Assert.True(next.Favorites!.Count <= ComparisonSelection.MaxSeries);
    }

    // ---------- Reconcile ----------

    [Fact]
    public void Reconcile_ActiveTemporaryPromoted_JoinsTheExplicitChoice()
    {
        CompareCandidate[] before = [T("BRL"), F("USD"), F("GBP"), F("JPY")];
        CompareCandidate[] after = [F("USD"), F("GBP"), F("JPY"), F("BRL")];
        var choice = Choice(["GBP"]);

        var next = ComparisonSelection.Reconcile(before, after, choice);

        Assert.Equal(["GBP", "BRL"], next.Favorites);
        Assert.Equal(["GBP", "BRL"], ComparisonSelection.Resolve(after, next));
    }

    [Fact]
    public void Reconcile_PromotedWithoutChoice_NothingToDo()
    {
        CompareCandidate[] before = [T("BRL"), F("USD")];
        CompareCandidate[] after = [F("USD"), F("BRL")];

        Assert.Same(ComparisonChoice.Default, ComparisonSelection.Reconcile(before, after, ComparisonChoice.Default));
    }

    [Fact]
    public void Reconcile_InactiveTemporaryPromoted_StaysOut()
    {
        CompareCandidate[] before = [T("BRL"), F("USD"), F("GBP")];
        CompareCandidate[] after = [F("USD"), F("GBP"), F("BRL")];
        var choice = Choice(["USD"], "BRL");

        var next = ComparisonSelection.Reconcile(before, after, choice);

        Assert.Equal(["USD"], next.Favorites);
        Assert.Empty(next.TemporariesOff); // BRL is no longer a temporary currency.
    }

    [Fact]
    public void Reconcile_PromotedBeyondFour_KeepsTheCurvesThatWereActive()
    {
        CompareCandidate[] before = [T("BRL"), F("USD"), F("GBP"), F("JPY"), F("CHF")];
        CompareCandidate[] after = [F("USD"), F("GBP"), F("JPY"), F("CHF"), F("BRL")];
        var choice = Choice(["USD", "GBP", "JPY", "CHF"]);
        Assert.Equal(["BRL", "USD", "GBP", "JPY"], ComparisonSelection.Resolve(before, choice));

        var next = ComparisonSelection.Reconcile(before, after, choice);

        Assert.Equal(["USD", "GBP", "JPY", "BRL"], next.Favorites);
    }

    [Fact]
    public void Reconcile_ClosedTemporary_LeavesTheTemporariesOff()
    {
        CompareCandidate[] before = [T("BRL"), F("USD"), F("GBP")];
        CompareCandidate[] after = [F("USD"), F("GBP")];

        var next = ComparisonSelection.Reconcile(before, after, Choice(null, "BRL"));

        Assert.Empty(next.TemporariesOff);
        Assert.Null(next.Favorites);
    }

    [Fact]
    public void Reconcile_SameList_ReturnsTheSameChoice()
    {
        var choice = Choice(["USD"], "BRL");
        CompareCandidate[] displayed = [T("BRL"), F("USD"), F("GBP")];

        Assert.Same(choice, ComparisonSelection.Reconcile(displayed, displayed, choice));
    }
}
