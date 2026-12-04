using xRate.Core.History;
using xRate.Core.Hosting;
using xRate.Core.Settings;

namespace xRate.Core.Tests.Hosting;

public sealed class DemoPreferencesSeedTests
{
    [Fact]
    public void Create_IsDeterministic_AndReturnsNewInstances()
    {
        var a = DemoPreferencesSeed.Create();
        var b = DemoPreferencesSeed.Create();

        Assert.NotSame(a, b);
        Assert.NotSame(a.Favorites, b.Favorites);
        Assert.Equal(a.SourceCurrency, b.SourceCurrency);
        Assert.Equal(a.Favorites, b.Favorites);
        Assert.Equal(a.SelectedFavorite, b.SelectedFavorite);
        Assert.Equal(a.LastAmountText, b.LastAmountText);
    }

    [Fact]
    public void Create_MatchesMockups()
    {
        var p = DemoPreferencesSeed.Create();

        Assert.Equal("EUR", p.SourceCurrency);
        Assert.Equal(["USD", "GBP", "JPY", "CHF", "XAU"], p.Favorites);
        Assert.Equal("USD", p.SelectedFavorite);
        Assert.Equal("1250", p.LastAmountText);
        Assert.Equal(AppPreferences.CurrentSchemaVersion, p.SchemaVersion);
        Assert.DoesNotContain(p.SourceCurrency, p.Favorites);
        Assert.Null(p.LanguageOverride);
        Assert.Null(p.MainPlacement);
        Assert.Equal(AppTheme.System, p.Theme);
        Assert.False(p.StayInTray);
    }

    [Fact]
    public void Create_RatingNeverRequested()
    {
        var p = DemoPreferencesSeed.Create();

        Assert.Equal(0, p.Rating.ConversionCount);
        Assert.Equal(0, p.Rating.ActiveDays);
        Assert.Null(p.Rating.PromptedUtc);
        Assert.False(new RatingPolicy(p.Rating).ShouldPrompt(isDemoMode: false));
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void Create_OnboardingFollowsParameter(bool completed)
    {
        Assert.Equal(completed, DemoPreferencesSeed.Create(completed).Onboarding.Completed);
    }

    [Fact]
    public void Create_DefaultIsOnboardingCompleted()
    {
        Assert.True(DemoPreferencesSeed.Create().Onboarding.Completed);
    }

    // ---------- Phase 9 : profil de démo ----------

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void Create_NullProfile_IsStrictlyTheSeed(bool completed)
    {
        AssertSamePreferences(DemoPreferencesSeed.Create(completed), DemoPreferencesSeed.Create(completed, profile: null));
    }

    [Fact]
    public void Create_DefaultProfile_IsTheSeed()
    {
        AssertSamePreferences(DemoPreferencesSeed.Create(), DemoPreferencesSeed.Create(true, DemoProfile.Default));
    }

    [Fact]
    public void Create_Profile_AppliesItsValues()
    {
        var profile = DemoProfile.Create("JPY", 100000, ["USD", "EUR", "CNY"], "EUR", HistoryRange.Year);

        var p = DemoPreferencesSeed.Create(false, profile);

        Assert.Equal("JPY", p.SourceCurrency);
        Assert.Equal("100000", p.LastAmountText);
        Assert.Equal(["USD", "EUR", "CNY"], p.Favorites);
        Assert.Equal("EUR", p.SelectedFavorite);
        Assert.Equal(HistoryRange.Year, p.ChartRange);
        Assert.False(p.Onboarding.Completed);
        Assert.NotSame(profile.Favorites, p.Favorites);
        // Le reste de la graine est inchangé.
        Assert.Equal(AppTheme.System, p.Theme);
        Assert.True(p.ShowHistoryChart);
        Assert.Equal(0, p.Rating.ConversionCount);
    }

    private static void AssertSamePreferences(AppPreferences expected, AppPreferences actual)
    {
        Assert.Equal(expected.SchemaVersion, actual.SchemaVersion);
        Assert.Equal(expected.SourceCurrency, actual.SourceCurrency);
        Assert.Equal(expected.Favorites, actual.Favorites);
        Assert.Equal(expected.SelectedFavorite, actual.SelectedFavorite);
        Assert.Equal(expected.LastAmountText, actual.LastAmountText);
        Assert.Equal(expected.ShowSparklines, actual.ShowSparklines);
        Assert.Equal(expected.ShowHistoryChart, actual.ShowHistoryChart);
        Assert.Equal(expected.IsChartExpanded, actual.IsChartExpanded);
        Assert.Equal(expected.ChartRange, actual.ChartRange);
        Assert.Equal(expected.Theme, actual.Theme);
        Assert.Equal(expected.UseWindowsAccent, actual.UseWindowsAccent);
        Assert.Equal(expected.LanguageOverride, actual.LanguageOverride);
        Assert.Equal(expected.StayInTray, actual.StayInTray);
        Assert.Equal(expected.Onboarding.Completed, actual.Onboarding.Completed);
        Assert.Equal(expected.Rating.ConversionCount, actual.Rating.ConversionCount);
    }
}
