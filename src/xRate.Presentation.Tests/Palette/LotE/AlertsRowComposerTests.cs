using xRate.Core.Alerts;
using xRate.Presentation.Palette;
using static xRate.Presentation.Tests.Palette.PaletteFixtures;

namespace xRate.Presentation.Tests.Palette.LotE;

/// <summary>Lot E (E7) : alertes en lecture seule, puis « Create an alert in xRate ».</summary>
public class AlertsRowComposerTests
{
    private static RateAlert Alert(AlertDirection direction, bool enabled = true, bool rearm = true, DateTime? reached = null) =>
        new(Guid.NewGuid(), "EUR", "USD", direction, 1.1, enabled, rearm, reached, null);

    private static IReadOnlyList<PaletteRow> Build(params RateAlert[] alerts) =>
        AlertsRowComposer.Build(alerts, Context(), Rates, utc => utc);

    [Fact]
    public void Build_Empty_NoAlertsThenCreateLink()
    {
        IReadOnlyList<PaletteRow> rows = Build();
        Assert.Equal(["No alerts yet", "Create an alert in xRate"], rows.Select(r => r.Title));
        Assert.Equal(PaletteActionKind.LaunchApp, rows[^1].Primary.Kind);
    }

    [Fact]
    public void Build_Alert_SummaryRateStatus()
    {
        IReadOnlyList<PaletteRow> rows = Build(Alert(AlertDirection.Above), Alert(AlertDirection.Below, enabled: false));

        Assert.Equal(3, rows.Count);
        Assert.Equal(PaletteRowKind.Alert, rows[0].Kind);
        Assert.StartsWith("EUR/USD above 1.1", rows[0].Title, StringComparison.Ordinal);
        Assert.StartsWith("EUR/USD below 1.1", rows[1].Title, StringComparison.Ordinal);
        Assert.StartsWith("Current rate: 1.0968", rows[0].Subtitle, StringComparison.Ordinal);
        Assert.Equal(["active"], rows[0].Tags);
        Assert.Equal(["off"], rows[1].Tags);
        Assert.Equal(PaletteActionKind.OpenPair, rows[0].Primary.Kind);
    }

    [Fact]
    public void Build_OneShotReached_ShowsDate()
    {
        PaletteRow row = Build(Alert(AlertDirection.Above, enabled: false, rearm: false, reached: new DateTime(2026, 12, 3, 14, 32, 0)))[0];
        Assert.Equal(["reached on 12/3/2026 2:32 PM"], row.Tags);
    }

    [Fact]
    public void Build_NoRate_EmptySubtitle()
    {
        PaletteRow row = AlertsRowComposer.Build([Alert(AlertDirection.Above)], Context(), NoRates, utc => utc)[0];
        Assert.Equal(string.Empty, row.Subtitle);
    }
}
