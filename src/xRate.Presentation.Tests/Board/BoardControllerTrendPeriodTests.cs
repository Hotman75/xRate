using xRate.Core.Currencies;
using xRate.Core.History;
using xRate.Core.Settings;
using static xRate.Presentation.Tests.Board.BoardTestContext;

namespace xRate.Presentation.Tests.Board;

/// <summary>The favorites' curves and change follow the "Trend period" setting, reloaded as soon as it changes.</summary>
public class BoardControllerTrendPeriodTests
{
    private const double Tolerance = 1e-9;

    private static AppPreferences With(TrendPeriod period)
    {
        var p = DefaultPreferences();
        p.TrendPeriod = period;
        return p;
    }

    /// <summary>Daily series ending on 29/11/2026.</summary>
    private static RateSeries Series(CurrencyCode quote, params double[] values)
    {
        var last = new DateOnly(2026, 11, 29);
        var points = new RatePoint[values.Length];
        for (int i = 0; i < values.Length; i++) points[i] = new RatePoint(last.AddDays(i - values.Length + 1), values[i]);
        return new RateSeries(Eur, quote, points, IsStale: false);
    }

    /// <summary>One week: +10 %; one year: 400 days from 1.0 to 1.5 (+50 %).</summary>
    private static void Load(BoardTestContext ctx)
    {
        ctx.History.Sparklines["USD"] = Series(Usd, 1.0, 1.05, 1.1);
        ctx.History.PeriodSparklines[TrendPeriod.Year] = new()
        {
            ["USD"] = Series(Usd, [.. Enumerable.Range(0, 400).Select(i => i < 399 ? 1.0 : 1.5)]),
        };
    }

    private static xRate.Core.Board.FavoriteQuote UsdQuote(xRate.Presentation.Board.BoardController board) =>
        board.State.Quotes.Single(q => q.Currency.Code == Usd);

    [Fact]
    public void Default_OneWeek()
    {
        using var ctx = new BoardTestContext();
        Load(ctx);

        var board = ctx.Create();

        Assert.Equal([TrendPeriod.Week], ctx.History.SparklinePeriods);
        Assert.Equal(TrendPeriod.Week, UsdQuote(board).ChangePeriod);
        Assert.Equal(10, UsdQuote(board).ChangePercent7d!.Value, Tolerance);
    }

    [Fact]
    public void StoredPeriod_UsedFromTheStart()
    {
        using var ctx = new BoardTestContext(With(TrendPeriod.Year));
        Load(ctx);

        var board = ctx.Create();

        Assert.Equal([TrendPeriod.Year], ctx.History.SparklinePeriods);
        Assert.Equal(TrendPeriod.Year, UsdQuote(board).ChangePeriod);
        Assert.Equal(50, UsdQuote(board).ChangePercent7d!.Value, Tolerance);
        Assert.Equal(400, UsdQuote(board).Sparkline!.Points.Count);
    }

    [Fact]
    public void UndefinedStoredPeriod_OneWeek()
    {
        using var ctx = new BoardTestContext(With((TrendPeriod)42));
        Load(ctx);

        var board = ctx.Create();

        Assert.Equal([TrendPeriod.Week], ctx.History.SparklinePeriods);
        Assert.Equal(TrendPeriod.Week, UsdQuote(board).ChangePeriod);
    }

    [Fact]
    public async Task PeriodChanged_CurvesReloadedAtOnce()
    {
        using var ctx = new BoardTestContext();
        Load(ctx);
        var board = ctx.Create();

        await ctx.Preferences.SaveAsync(With(TrendPeriod.Year), TestContext.Current.CancellationToken);

        Assert.Equal([TrendPeriod.Week, TrendPeriod.Year], ctx.History.SparklinePeriods);
        Assert.Equal(TrendPeriod.Year, UsdQuote(board).ChangePeriod);
        Assert.Equal(50, UsdQuote(board).ChangePercent7d!.Value, Tolerance);
    }

    [Fact]
    public async Task OtherSettingChanged_CurvesNotReloaded()
    {
        using var ctx = new BoardTestContext();
        Load(ctx);
        ctx.Create();
        var p = DefaultPreferences();
        p.ShowSparklines = false;

        await ctx.Preferences.SaveAsync(p, TestContext.Current.CancellationToken);

        Assert.Equal([TrendPeriod.Week], ctx.History.SparklinePeriods);
    }

    [Fact]
    public async Task RowEdit_KeepsThePeriod()
    {
        using var ctx = new BoardTestContext();
        Load(ctx);
        var board = ctx.Create();
        await ctx.Preferences.SaveAsync(With(TrendPeriod.Year), TestContext.Current.CancellationToken);

        Assert.True(board.SetRowText(Gbp, "10"));

        Assert.Equal(TrendPeriod.Year, UsdQuote(board).ChangePeriod);
        Assert.Equal(50, UsdQuote(board).ChangePercent7d!.Value, Tolerance);
    }
}
