using xRate.Core.Settings;

namespace xRate.Core.Tests.Settings;

public class RatingPolicyTests
{
    private static readonly DateOnly Day1 = new(2026, 11, 28);

    private static RatingPolicy Record(RatingState state, int conversions, int days)
    {
        var policy = new RatingPolicy(state);
        for (int i = 0; i < conversions; i++)
        {
            policy.RecordConversion(Day1.AddDays(i * days / conversions));
        }
        return policy;
    }

    [Fact]
    public void RecordConversion_CountsConversionsAndDistinctDays()
    {
        var state = new RatingState();
        var policy = new RatingPolicy(state);

        policy.RecordConversion(Day1);
        policy.RecordConversion(Day1);
        policy.RecordConversion(Day1.AddDays(1));

        Assert.Equal(3, state.ConversionCount);
        Assert.Equal(2, state.ActiveDays);
        Assert.Equal(Day1.AddDays(1), state.LastActiveDay);
    }

    [Fact]
    public void RecordConversion_ClockGoingBack_DoesNotCountDayTwice()
    {
        var state = new RatingState();
        var policy = new RatingPolicy(state);

        policy.RecordConversion(Day1.AddDays(1));
        policy.RecordConversion(Day1);
        policy.RecordConversion(Day1.AddDays(1));

        Assert.Equal(3, state.ConversionCount);
        Assert.Equal(1, state.ActiveDays);
    }

    [Fact]
    public void ShouldPrompt_ThresholdsReached_True()
    {
        var policy = Record(new RatingState(), conversions: 10, days: 3);

        Assert.True(policy.ShouldPrompt(isDemoMode: false));
    }

    [Fact]
    public void ShouldPrompt_NotEnoughConversions_False()
    {
        var policy = Record(new RatingState(), conversions: 9, days: 3);

        Assert.False(policy.ShouldPrompt(isDemoMode: false));
    }

    [Fact]
    public void ShouldPrompt_NotEnoughDays_False()
    {
        var policy = Record(new RatingState(), conversions: 50, days: 2);

        Assert.False(policy.ShouldPrompt(isDemoMode: false));
    }

    [Fact]
    public void ShouldPrompt_DemoMode_False()
    {
        var policy = Record(new RatingState(), conversions: 10, days: 3);

        Assert.False(policy.ShouldPrompt(isDemoMode: true));
    }

    [Fact]
    public void MarkPrompted_NeverPromptsAgain()
    {
        var state = new RatingState();
        var policy = Record(state, conversions: 10, days: 3);
        var now = new DateTime(2026, 11, 30, 9, 0, 0, DateTimeKind.Utc);

        policy.MarkPrompted(now);
        policy.RecordConversion(Day1.AddDays(10));

        Assert.Equal(now, state.PromptedUtc);
        Assert.False(policy.ShouldPrompt(isDemoMode: false));
    }

    [Fact]
    public void AlreadyPromptedState_NeverPrompts()
    {
        var state = new RatingState { ConversionCount = 100, ActiveDays = 30, PromptedUtc = DateTime.UtcNow };

        Assert.False(new RatingPolicy(state).ShouldPrompt(isDemoMode: false));
    }
}
