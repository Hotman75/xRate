using xRate.Core.Alerts;
using xRate.Presentation.Alerts;
using xRate.Presentation.Tests.Fakes;
using xRate.Presentation.Text;

namespace xRate.Presentation.Tests.Alerts;

public class AlertCheckPipelineTests
{
    private readonly FakeAlertChecker _checker = new();
    private readonly FakeAlertNotifier _notifier = new();
    private readonly FakeAlertStore _store = new();
    private readonly FakeBackgroundAlertTask _task = new();

    private AlertCheckPipeline Create() =>
        new(_checker, new AlertNotificationComposer(EnglishAppTexts.Instance), _notifier, new AlertScheduleSynchronizer(_store, _task));

    private static readonly string[] Quotes = ["USD", "GBP", "JPY", "CHF", "CAD"];

    private static List<AlertHit> Hits(int count) =>
        Enumerable.Range(0, count).Select(i => TestAlerts.Hit(Quotes[i], 2)).ToList();

    [Fact]
    public async Task NoHit_NothingShown_ScheduleSynced()
    {
        _store.Alerts.Add(TestAlerts.Create());

        var hits = await Create().RunAsync(TestContext.Current.CancellationToken);

        Assert.Empty(hits);
        Assert.Empty(_notifier.Shown);
        Assert.Equal(1, _task.RegisterCount);
    }

    [Fact]
    public async Task OneHit_OneNotification()
    {
        _checker.Hits = Hits(1);

        var hits = await Create().RunAsync(TestContext.Current.CancellationToken);

        Assert.Single(hits);
        var n = Assert.Single(_notifier.Shown);
        Assert.Equal(_checker.Hits[0].Alert.Id.ToString(), n.Tag);
    }

    [Fact]
    public async Task ThreeHits_ThreeNotifications_NoSummary()
    {
        _checker.Hits = Hits(3);

        await Create().RunAsync(TestContext.Current.CancellationToken);

        Assert.Equal(3, _notifier.Shown.Count);
        Assert.DoesNotContain(_notifier.Shown, n => n.Tag == AlertNotificationComposer.SummaryTag);
    }

    [Fact]
    public async Task FiveHits_ThreeNotificationsAndSummaryOfTheRest()
    {
        _checker.Hits = Hits(5);

        var hits = await Create().RunAsync(TestContext.Current.CancellationToken);

        Assert.Equal(5, hits.Count);
        Assert.Equal(AlertCheckPipeline.MaxToastsPerRun + 1, _notifier.Shown.Count);
        Assert.Equal(_checker.Hits.Take(3).Select(h => h.Alert.Id.ToString()), _notifier.Shown.Take(3).Select(n => n.Tag));
        var summary = _notifier.Shown[3];
        Assert.Equal(AlertNotificationComposer.SummaryTag, summary.Tag);
        Assert.Equal("2 rate alerts reached", summary.Title);
    }

    [Fact]
    public async Task NotifierUnavailable_NothingShown_HitsReturned()
    {
        _checker.Hits = Hits(2);
        _notifier.IsAvailable = false;

        var hits = await Create().RunAsync(TestContext.Current.CancellationToken);

        Assert.Equal(2, hits.Count);
        Assert.Empty(_notifier.Shown);
    }

    [Fact]
    public async Task CheckerThrows_NeverThrows_ScheduleStillSynced()
    {
        _checker.Failure = new InvalidOperationException("boom");

        var hits = await Create().RunAsync(TestContext.Current.CancellationToken);

        Assert.Empty(hits);
        Assert.Empty(_notifier.Shown);
        Assert.Equal(1, _task.UnregisterCount);
    }

    [Fact]
    public async Task OneShotAlertTurnedOff_TaskUnregistered()
    {
        _store.Alerts.Add(TestAlerts.Create(enabled: false, triggered: DateTime.UtcNow));
        _checker.Hits = Hits(1);

        await Create().RunAsync(TestContext.Current.CancellationToken);

        Assert.Equal(1, _task.UnregisterCount);
    }

    [Fact]
    public async Task Canceled_NeverThrows()
    {
        using var cts = new CancellationTokenSource();
        cts.Cancel();

        var hits = await Create().RunAsync(cts.Token);

        Assert.Empty(hits);
    }
}
