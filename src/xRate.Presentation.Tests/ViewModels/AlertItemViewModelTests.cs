using System.Globalization;
using xRate.Core.Alerts;
using xRate.Presentation.Tests.Fakes;
using xRate.Presentation.Text;
using xRate.Presentation.ViewModels;

namespace xRate.Presentation.Tests.ViewModels;

/// <summary>Item of the alerts list: summary, status, accessible names.</summary>
public sealed class AlertItemViewModelTests : IDisposable
{
    private static readonly CultureInfo Invariant = CultureInfo.InvariantCulture;
    private static readonly EnglishAppTexts Texts = EnglishAppTexts.Instance;
    private static readonly DateTime Reached = new(2026, 12, 1, 10, 42, 0, DateTimeKind.Utc);

    private readonly AlertsTestContext _ctx = new();

    public void Dispose() => _ctx.Dispose();

    [Fact]
    public void Summary_AboveAndBelow()
    {
        Assert.Equal("EUR/USD above 1.1000", AlertItemViewModel.SummaryOf(TestAlerts.Create(), Texts, Invariant));
        Assert.Equal("EUR/GBP below 0.8450",
            AlertItemViewModel.SummaryOf(TestAlerts.Create(quote: "GBP", direction: AlertDirection.Below, threshold: 0.845), Texts, Invariant));
    }

    [Fact]
    public void Summary_French() =>
        Assert.Equal("EUR/USD above 1,1000",
            AlertItemViewModel.SummaryOf(TestAlerts.Create(), Texts, CultureInfo.GetCultureInfo("fr-FR")));

    [Fact]
    public void Status_Active() =>
        Assert.Equal("Active", AlertItemViewModel.StatusOf(TestAlerts.Create(triggered: Reached), Texts, Invariant));

    [Fact]
    public void Status_OneShotTriggered_ReachedOnLocalTime()
    {
        var alert = TestAlerts.Create(enabled: false, triggered: Reached);

        string expected = "Reached on " + Reached.ToLocalTime().ToString("g", Invariant);
        Assert.Equal(expected, AlertItemViewModel.StatusOf(alert, Texts, Invariant));
    }

    [Fact]
    public void Status_OffWhenNeverTriggeredOrRearm()
    {
        Assert.Equal("Off", AlertItemViewModel.StatusOf(TestAlerts.Create(enabled: false), Texts, Invariant));
        Assert.Equal("Off", AlertItemViewModel.StatusOf(TestAlerts.Create(enabled: false, rearm: true, triggered: Reached), Texts, Invariant));
    }

    [Fact]
    public void FormatReached_UnspecifiedKindTreatedAsUtc()
    {
        var unspecified = DateTime.SpecifyKind(Reached, DateTimeKind.Unspecified);

        Assert.Equal(AlertItemViewModel.FormatReached(Reached, Invariant), AlertItemViewModel.FormatReached(unspecified, Invariant));
    }

    [Fact]
    public async Task AccessibleNames()
    {
        _ctx.Store.Alerts.Add(TestAlerts.Create());
        await _ctx.Vm.LoadAsync(TestContext.Current.CancellationToken);

        var item = _ctx.Vm.Items[0];

        Assert.Equal("EUR/USD above 1.1000, Active", item.AccessibleName);
        Assert.Equal(Texts.AlertEditName(item.Summary), item.EditName);
        Assert.Equal(Texts.AlertDeleteName(item.Summary), item.DeleteName);
        Assert.Equal(Texts.AlertToggleName(item.Summary), item.ToggleName);
    }
}
