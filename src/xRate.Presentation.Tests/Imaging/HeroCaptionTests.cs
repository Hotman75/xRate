using xRate.Core.Charting;
using xRate.Presentation.Imaging;

namespace xRate.Presentation.Tests.Imaging;

public sealed class HeroCaptionTests
{
    private static readonly HeroCaption Full = new("EUR → USD · 30 days", "1.0834", "▲ 0.42% 7d", TrendDirection.Up);

    [Fact]
    public void CanStandIn_CaptionBeforeTheSeries_ForTheFullCaption() =>
        Assert.True(HeroCaption.CanStandIn(new HeroCaption("EUR → USD", "1.0834"), Full));

    [Fact]
    public void CanStandIn_SameCaption() => Assert.True(HeroCaption.CanStandIn(Full, Full with { }));

    [Fact]
    public void CanStandIn_NoText_OnlyForNoText()
    {
        Assert.True(HeroCaption.CanStandIn(null, null));
        Assert.False(HeroCaption.CanStandIn(null, Full));
        Assert.False(HeroCaption.CanStandIn(Full, null));
    }

    [Fact]
    public void CanStandIn_OtherRate_No() => Assert.False(HeroCaption.CanStandIn(Full with { Value = "1.0835" }, Full));

    [Fact]
    public void CanStandIn_OtherBadge_No()
    {
        Assert.False(HeroCaption.CanStandIn(Full with { Badge = "▲ 0.40% 7d" }, Full));
        Assert.False(HeroCaption.CanStandIn(Full with { BadgeDirection = TrendDirection.Down }, Full));
        Assert.False(HeroCaption.CanStandIn(Full, Full with { Badge = null }));
    }

    [Fact]
    public void CanStandIn_OtherLabel_No() => Assert.False(HeroCaption.CanStandIn(Full with { Label = "EUR → USD · 30 jours" }, Full));
}
