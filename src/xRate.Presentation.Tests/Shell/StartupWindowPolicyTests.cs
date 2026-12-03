using xRate.Presentation.Shell;

namespace xRate.Presentation.Tests.Shell;

/// <summary>Phase 11 (T8) : démarrage avec Windows, fenêtre masquée seulement dans le cas prévu.</summary>
public class StartupWindowPolicyTests
{
    public static TheoryData<bool, bool, bool, bool> AllCombinations()
    {
        var data = new TheoryData<bool, bool, bool, bool>();
        foreach (bool a in new[] { false, true })
            foreach (bool b in new[] { false, true })
                foreach (bool c in new[] { false, true })
                    foreach (bool d in new[] { false, true })
                        data.Add(a, b, c, d);
        return data;
    }

    [Theory]
    [MemberData(nameof(AllCombinations))]
    public void ShouldStartHidden_OnlyForStartupTaskInTray_AfterOnboarding_OutsideDemo(
        bool isStartupTaskActivation, bool stayInTray, bool onboardingCompleted, bool isDemo)
    {
        bool expected = isStartupTaskActivation && stayInTray && onboardingCompleted && !isDemo;

        Assert.Equal(expected, StartupWindowPolicy.ShouldStartHidden(isStartupTaskActivation, stayInTray, onboardingCompleted, isDemo));
    }

    [Fact]
    public void ShouldStartHidden_TrueCase()
    {
        Assert.True(StartupWindowPolicy.ShouldStartHidden(true, true, true, false));
        Assert.False(StartupWindowPolicy.ShouldStartHidden(true, true, true, true));
    }

    [Fact]
    public void StartupTaskId_MatchesTheManifest()
    {
        Assert.Equal("xRateStartup", StartupTaskId.Value);
    }
}
