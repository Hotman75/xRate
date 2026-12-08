using xRate.Core.Board;
using xRate.Core.History;
using xRate.Core.Settings;
using static xRate.Core.Tests.Board.BoardTestData;

namespace xRate.Core.Tests.Board;

/// <summary>The favorites' change follows the "Trend period" setting and carries it.</summary>
public class BoardBuilderTrendPeriodTests
{
    private const double Tolerance = 1e-9;

    /// <summary>40 daily USD points ending on 29/11: 1.00 up to 29/10, then 1.10 (last week flat at 1.10).</summary>
    private static Dictionary<string, RateSeries> MonthSparklines()
    {
        var values = Enumerable.Range(0, 40).Select(i => i <= 8 ? 1.0 : 1.1).ToArray();
        return new() { ["USD"] = Series(Eur, Usd, values) };
    }

    [Fact]
    public void Build_DefaultPeriod_IsOneWeek()
    {
        var quote = BoardBuilder.Build(Eur, 1, [UsDollar], RateOf, MonthSparklines())[0];

        Assert.Equal(TrendPeriod.Week, quote.ChangePeriod);
        Assert.Equal(0, quote.ChangePercent7d!.Value, Tolerance);
    }

    [Fact]
    public void Build_Month_ChangeOverOneMonth()
    {
        var quote = BoardBuilder.Build(Eur, 1, [UsDollar], RateOf, MonthSparklines(), trendPeriod: TrendPeriod.Month)[0];

        Assert.Equal(TrendPeriod.Month, quote.ChangePeriod);
        Assert.Equal(10, quote.ChangePercent7d!.Value, Tolerance);
    }

    [Fact]
    public void ApplyRowEdit_KeepsThePeriod()
    {
        var edit = BoardBuilder.ApplyRowEdit(Eur, Usd, 100, [UsDollar], RateOf, MonthSparklines(), trendPeriod: TrendPeriod.Month)!;

        Assert.Equal(TrendPeriod.Month, edit.Quotes[0].ChangePeriod);
        Assert.Equal(10, edit.Quotes[0].ChangePercent7d!.Value, Tolerance);
    }
}
