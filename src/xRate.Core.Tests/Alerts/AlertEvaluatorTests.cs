using xRate.Core.Alerts;
using static xRate.Core.Tests.Alerts.AlertTestData;

namespace xRate.Core.Tests.Alerts;

public class AlertEvaluatorTests
{
    [Fact]
    public void FirstRate_BelowThreshold_InitializesSideWithoutTrigger()
    {
        var result = AlertEvaluator.Evaluate(Alert(threshold: 1.10), 1.05, Now);

        Assert.False(result.Triggered);
        Assert.Equal(AlertDirection.Below, result.Alert.LastSide);
        Assert.Null(result.Alert.LastTriggeredUtc);
    }

    [Fact]
    public void FirstRate_AlreadyBeyondThreshold_InitializesSideWithoutTrigger()
    {
        var result = AlertEvaluator.Evaluate(Alert(threshold: 1.10), 1.20, Now);

        Assert.False(result.Triggered);
        Assert.Equal(AlertDirection.Above, result.Alert.LastSide);
        Assert.True(result.Alert.IsEnabled);
    }

    [Fact]
    public void Above_CrossingUp_Triggers()
    {
        var alert = Alert(threshold: 1.10, lastSide: AlertDirection.Below);

        var result = AlertEvaluator.Evaluate(alert, 1.11, Now);

        Assert.True(result.Triggered);
        Assert.Equal(AlertDirection.Above, result.Alert.LastSide);
        Assert.Equal(Now, result.Alert.LastTriggeredUtc);
        Assert.True(result.Alert.IsEnabled);
    }

    [Fact]
    public void Above_RateEqualToThreshold_CountsAsCrossed()
    {
        var alert = Alert(threshold: 1.10, lastSide: AlertDirection.Below);

        Assert.True(AlertEvaluator.Evaluate(alert, 1.10, Now).Triggered);
    }

    [Fact]
    public void Below_CrossingDown_Triggers()
    {
        var alert = Alert(direction: AlertDirection.Below, threshold: 1.00, lastSide: AlertDirection.Above);

        var result = AlertEvaluator.Evaluate(alert, 0.99, Now);

        Assert.True(result.Triggered);
        Assert.Equal(AlertDirection.Below, result.Alert.LastSide);
    }

    [Fact]
    public void Below_RateEqualToThreshold_CountsAsCrossed()
    {
        var alert = Alert(direction: AlertDirection.Below, threshold: 1.00, lastSide: AlertDirection.Above);

        Assert.True(AlertEvaluator.Evaluate(alert, 1.00, Now).Triggered);
    }

    [Fact]
    public void Below_CrossingUp_DoesNotTrigger()
    {
        var alert = Alert(direction: AlertDirection.Below, threshold: 1.00, lastSide: AlertDirection.Below);

        var result = AlertEvaluator.Evaluate(alert, 1.05, Now);

        Assert.False(result.Triggered);
        Assert.Equal(AlertDirection.Above, result.Alert.LastSide);
    }

    [Fact]
    public void StayingBeyondThreshold_DoesNotTriggerAgain()
    {
        var alert = Alert(threshold: 1.10, lastSide: AlertDirection.Above, lastTriggeredUtc: Now.AddDays(-1));

        var result = AlertEvaluator.Evaluate(alert, 1.30, Now);

        Assert.False(result.Triggered);
        Assert.Same(alert, result.Alert);
    }

    [Fact]
    public void Rearm_GoingBackThenCrossingAgain_TriggersAgain()
    {
        var alert = Alert(threshold: 1.10, lastSide: AlertDirection.Below);

        var first = AlertEvaluator.Evaluate(alert, 1.12, Now);
        var back = AlertEvaluator.Evaluate(first.Alert, 1.05, Now.AddHours(2));
        var second = AlertEvaluator.Evaluate(back.Alert, 1.15, Now.AddHours(3));

        Assert.True(first.Triggered);
        Assert.False(back.Triggered);
        Assert.Equal(AlertDirection.Below, back.Alert.LastSide);
        Assert.True(second.Triggered);
        Assert.Equal(Now.AddHours(3), second.Alert.LastTriggeredUtc);
    }

    [Fact]
    public void OneShot_DisablesAfterTrigger()
    {
        var alert = Alert(threshold: 1.10, rearm: false, lastSide: AlertDirection.Below);

        var result = AlertEvaluator.Evaluate(alert, 1.12, Now);

        Assert.True(result.Triggered);
        Assert.False(result.Alert.IsEnabled);
    }

    [Fact]
    public void DisabledAlert_IsIgnored()
    {
        var alert = Alert(threshold: 1.10, isEnabled: false, lastSide: AlertDirection.Below);

        var result = AlertEvaluator.Evaluate(alert, 1.20, Now);

        Assert.False(result.Triggered);
        Assert.Same(alert, result.Alert);
    }

    [Theory]
    [InlineData(0.0)]
    [InlineData(-1.0)]
    [InlineData(double.NaN)]
    [InlineData(double.PositiveInfinity)]
    [InlineData(double.NegativeInfinity)]
    public void InvalidRate_IsIgnored(double rate)
    {
        var alert = Alert(direction: AlertDirection.Below, threshold: 1.10, lastSide: AlertDirection.Above);

        var result = AlertEvaluator.Evaluate(alert, rate, Now);

        Assert.False(result.Triggered);
        Assert.Same(alert, result.Alert);
    }

    [Fact]
    public void InvalidRate_OnFirstCheck_DoesNotInitializeSide()
    {
        var alert = Alert();

        Assert.Null(AlertEvaluator.Evaluate(alert, double.NaN, Now).Alert.LastSide);
    }

    [Fact]
    public void Cooldown_CrossingWithinOneHour_IsDeferred()
    {
        var alert = Alert(threshold: 1.10, lastSide: AlertDirection.Below, lastTriggeredUtc: Now.AddMinutes(-30));

        var result = AlertEvaluator.Evaluate(alert, 1.12, Now);

        Assert.False(result.Triggered);
        Assert.Equal(AlertDirection.Below, result.Alert.LastSide);
        Assert.Same(alert, result.Alert);
    }

    [Fact]
    public void Cooldown_DeferredCrossing_TriggersOnceCooldownElapsed()
    {
        var alert = Alert(threshold: 1.10, lastSide: AlertDirection.Below, lastTriggeredUtc: Now.AddMinutes(-30));

        var deferred = AlertEvaluator.Evaluate(alert, 1.12, Now);
        var later = AlertEvaluator.Evaluate(deferred.Alert, 1.12, Now.AddMinutes(30));

        Assert.False(deferred.Triggered);
        Assert.True(later.Triggered);
    }

    [Fact]
    public void Cooldown_ExactlyOneHour_AllowsTrigger()
    {
        var alert = Alert(threshold: 1.10, lastSide: AlertDirection.Below, lastTriggeredUtc: Now.AddHours(-1));

        Assert.True(AlertEvaluator.Evaluate(alert, 1.12, Now).Triggered);
    }

    [Fact]
    public void Cooldown_LastTriggerInFuture_DoesNotBlock()
    {
        var alert = Alert(threshold: 1.10, lastSide: AlertDirection.Below, lastTriggeredUtc: Now.AddDays(3));

        Assert.True(AlertEvaluator.Evaluate(alert, 1.12, Now).Triggered);
    }

    [Theory]
    [InlineData(AlertDirection.Above, 1.10, AlertDirection.Above)]
    [InlineData(AlertDirection.Above, 1.09, AlertDirection.Below)]
    [InlineData(AlertDirection.Below, 1.10, AlertDirection.Below)]
    [InlineData(AlertDirection.Below, 1.11, AlertDirection.Above)]
    public void SideOf_IsInclusiveTowardsDirection(AlertDirection direction, double rate, AlertDirection expected)
    {
        Assert.Equal(expected, AlertEvaluator.SideOf(Alert(direction: direction, threshold: 1.10), rate));
    }
}
