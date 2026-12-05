using xRate.Core.History;

namespace xRate.Presentation.Tests.Imaging;

/// <summary>Deterministic 30-day series for the hero tests and samples.</summary>
internal static class HeroSeries
{
    private static readonly DateOnly Start = new(2026, 11, 4);

    /// <summary>EUR/USD-like month: a bump, a dip, then a rise into the last day (shape of the mockup).</summary>
    public static List<RatePoint> Rising() => Build(i =>
        1.0760 + 0.0030 * Math.Sin(i / 29.0 * Math.PI * 2.6 - 0.6) + i * 0.00012 + 0.0003 * Math.Sin(i * 1.3)
        + (i > 22 ? (i - 22) * (i - 22) * 0.00011 : 0));

    /// <summary>Mostly falling month with some noise.</summary>
    public static List<RatePoint> Falling() => Build(i =>
        0.8590 - i * 0.00042 + 0.0018 * Math.Sin(i / 29.0 * Math.PI * 2.2) + 0.0004 * Math.Sin(i * 1.9));

    /// <summary>Pegged pair: every point equal.</summary>
    public static List<RatePoint> Flat() => Build(_ => 3.6725);

    public static List<RatePoint> Build(Func<int, double> rate, int days = 30)
    {
        var points = new List<RatePoint>(days);
        for (int i = 0; i < days; i++) points.Add(new RatePoint(Start.AddDays(i), rate(i)));
        return points;
    }
}
