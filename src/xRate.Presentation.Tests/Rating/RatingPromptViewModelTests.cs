using xRate.Core.Settings;
using xRate.Core.Tests.TestUtilities;
using xRate.Presentation.Rating;
using xRate.Presentation.Tests.Fakes;
using xRate.Presentation.Text;

namespace xRate.Presentation.Tests.Rating;

public class RatingPromptViewModelTests
{
    private static readonly DateTimeOffset Now = new(2026, 11, 30, 12, 0, 0, TimeSpan.Zero);

    private readonly StubPreferences _preferences = new();
    private readonly FakeStoreReview _store = new();

    private RatingPromptViewModel Create(bool isDemo = false) =>
        new(_preferences, _preferences.UpdateAsync, _store, new ManualTimeProvider(Now), isDemo, new EnglishAppTexts());

    private void ReachThreshold()
    {
        _preferences.Current.Rating.ConversionCount = RatingPolicy.MinConversions;
        _preferences.Current.Rating.ActiveDays = RatingPolicy.MinActiveDays;
    }

    [Fact]
    public void BelowThreshold_StaysClosed()
    {
        var vm = Create();

        Assert.False(vm.TryShowOnActivation(false, false));
        Assert.False(vm.IsOpen);
        Assert.Equal(0, _preferences.UpdateCount);
    }

    [Fact]
    public async Task ThresholdReached_OpensAndMarksPromptedImmediately()
    {
        ReachThreshold();
        var vm = Create();

        Assert.True(vm.TryShowOnActivation(false, false));
        await vm.LastWrite;

        Assert.True(vm.IsOpen);
        Assert.Equal(Now.UtcDateTime, _preferences.Current.Rating.PromptedUtc);
    }

    [Theory]
    [InlineData(true, false)]
    [InlineData(false, true)]
    public void EditingOrWelcomeOpen_DoesNotOpen(bool isEditing, bool isWelcomeOpen)
    {
        ReachThreshold();
        var vm = Create();

        Assert.False(vm.TryShowOnActivation(isEditing, isWelcomeOpen));
        Assert.False(vm.IsOpen);
        Assert.Null(_preferences.Current.Rating.PromptedUtc);

        Assert.True(vm.TryShowOnActivation(false, false));
    }

    [Fact]
    public void DemoMode_NeverOpens()
    {
        ReachThreshold();
        var vm = Create(isDemo: true);

        Assert.False(vm.TryShowOnActivation(false, false));
        Assert.Equal(0, _preferences.UpdateCount);
    }

    [Fact]
    public void AlreadyPrompted_NeverOpensAgain()
    {
        ReachThreshold();
        _preferences.Current.Rating.PromptedUtc = Now.UtcDateTime.AddDays(-30);

        Assert.False(Create().TryShowOnActivation(false, false));
    }

    [Fact]
    public void ShownOnce_PerSessionEvenIfWriteFailed()
    {
        ReachThreshold();
        _preferences.UpdateFailure = new IOException("locked");
        var vm = Create();

        Assert.True(vm.TryShowOnActivation(false, false));
        vm.LaterCommand.Execute(null);

        Assert.False(vm.IsOpen);
        Assert.False(vm.TryShowOnActivation(false, false));
    }

    [Fact]
    public async Task RateNow_ClosesAndRequestsStoreReview()
    {
        ReachThreshold();
        var vm = Create();
        vm.TryShowOnActivation(false, false);

        await vm.RateNowCommand.ExecuteAsync(null);

        Assert.False(vm.IsOpen);
        Assert.Equal(1, _store.RequestCount);
    }

    [Fact]
    public async Task RateNow_StoreFailure_IsSwallowed()
    {
        ReachThreshold();
        _store.Failure = new InvalidOperationException("no store");
        var vm = Create();
        vm.TryShowOnActivation(false, false);

        await vm.RateNowCommand.ExecuteAsync(null);

        Assert.False(vm.IsOpen);
    }

    [Fact]
    public void Later_ClosesWithoutStoreRequest()
    {
        ReachThreshold();
        var vm = Create();
        vm.TryShowOnActivation(false, false);

        vm.LaterCommand.Execute(null);

        Assert.False(vm.IsOpen);
        Assert.Equal(0, _store.RequestCount);
        Assert.NotNull(_preferences.Current.Rating.PromptedUtc);
    }
}
