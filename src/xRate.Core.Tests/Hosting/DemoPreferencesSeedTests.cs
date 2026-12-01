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
}
