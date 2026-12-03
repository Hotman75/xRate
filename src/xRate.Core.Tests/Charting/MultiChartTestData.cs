using xRate.Core.Charting;

namespace xRate.Core.Tests.Charting;

/// <summary>Normalized series for the Compare chart tests.</summary>
internal static class MultiChartTestData
{
    public static readonly DateOnly Day0 = new(2026, 1, 1);

    /// <summary>One point per (day offset, percent) pair.</summary>
    public static IReadOnlyList<NormalizedPoint> Series(params (int Day, double Percent)[] points) =>
        points.Select((p, i) => new NormalizedPoint(i, Day0.AddDays(p.Day), 1 + p.Percent / 100, p.Percent)).ToList();
}
