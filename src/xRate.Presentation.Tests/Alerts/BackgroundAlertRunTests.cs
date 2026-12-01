using xRate.Core.Models;
using xRate.Presentation.Alerts;
using xRate.Presentation.Tests.Fakes;
using xRate.Presentation.Text;

namespace xRate.Presentation.Tests.Alerts;

public class BackgroundAlertRunTests
{
    private readonly FakeRatesService _rates = new();
    private readonly FakeAlertChecker _checker = new();
    private readonly FakeAlertNotifier _notifier = new();
    private readonly FakeWidgetRefresher _widgets = new();

    private BackgroundAlertRun Create(TimeSpan? budget = null) => new(_rates, new AlertCheckPipeline(
        _checker, new AlertNotificationComposer(EnglishAppTexts.Instance), _notifier,
        new AlertScheduleSynchronizer(new FakeAlertStore(), new FakeBackgroundAlertTask())), _widgets, budget);

    [Fact]
    public void Budget_UnderWindowsLimit() => Assert.True(BackgroundAlertRun.Budget < TimeSpan.FromSeconds(30));

    [Fact]
    public async Task RefreshOk_ChecksNotifiesAndPushesWidgets()
    {
        _checker.Hits = [TestAlerts.Hit("USD", 1.2)];

        bool done = await Create().RunAsync(TestContext.Current.CancellationToken);

        Assert.True(done);
        Assert.Equal(1, _rates.RefreshCount);
        Assert.Equal(1, _checker.CallCount);
        Assert.Single(_notifier.Shown);
        Assert.Equal(1, _widgets.RefreshCount);
    }

    [Theory]
    [InlineData(SyncStatus.Offline)]
    [InlineData(SyncStatus.Error)]
    public async Task RefreshFailed_NoCheckNoWidget(SyncStatus status)
    {
        _rates.RefreshResult = status;

        bool done = await Create().RunAsync(TestContext.Current.CancellationToken);

        Assert.False(done);
        Assert.Equal(0, _checker.CallCount);
        Assert.Equal(0, _widgets.RefreshCount);
    }

    [Fact]
    public async Task Canceled_NeverThrows_NoCheck()
    {
        using var cts = new CancellationTokenSource();
        cts.Cancel();

        bool done = await Create().RunAsync(cts.Token);

        Assert.False(done);
        Assert.Equal(0, _checker.CallCount);
    }

    [Fact]
    public async Task WidgetFailure_Swallowed()
    {
        _widgets.Failure = new InvalidOperationException("no board");

        Assert.True(await Create().RunAsync(TestContext.Current.CancellationToken));
    }

    [Fact]
    public void InvalidBudget_Throws() =>
        Assert.Throws<ArgumentOutOfRangeException>(() => Create(TimeSpan.Zero));
}
