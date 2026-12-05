using xRate.Core.Charting;
using xRate.Core.Settings;
using xRate.Presentation.Text;

namespace xRate.Presentation.Tests.Text;

/// <summary>Accessible name and tooltip of a favorite's change name the "Trend period".</summary>
public class TrendChangeOverTextsTests
{
    private readonly EnglishAppTexts _texts = EnglishAppTexts.Instance;

    [Theory]
    [InlineData(TrendPeriod.Week, "up 1.2 % over 1 week")]
    [InlineData(TrendPeriod.Month, "up 1.2 % over 1 month")]
    [InlineData(TrendPeriod.ThreeMonths, "up 1.2 % over 3 months")]
    [InlineData(TrendPeriod.Year, "up 1.2 % over 1 year")]
    [InlineData((TrendPeriod)42, "up 1.2 % over 1 week")]
    public void NamesThePeriod(TrendPeriod period, string expected)
    {
        Assert.Equal(expected, _texts.TrendChangeOver(_texts.ChangeAccessible(TrendDirection.Up, "1.2 %"), period));
    }
}
