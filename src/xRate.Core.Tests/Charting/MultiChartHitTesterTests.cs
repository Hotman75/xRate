using xRate.Core.Charting;
using static xRate.Core.Tests.Charting.MultiChartTestData;

namespace xRate.Core.Tests.Charting;

/// <summary>Lecture au pointeur / clavier du graphe Comparer : une date, une valeur par série.</summary>
public class MultiChartHitTesterTests
{
    // Colonnes aux jours 0, 10, 20, 30 → X = 0, 100, 200, 300 (surface 300 x 100 sans marge).
    private static readonly MultiChartLayout Layout = MultiChartGeometry.Build(
        [Series((0, 0), (20, 2), (30, 3)), Series((10, 0), (30, 5)), Series((30, 0)), Series()],
        300, 100, ChartPadding.None, 0);

    [Fact]
    public void Nearest_SnapsToClosestColumn_TieGoesEarlier()
    {
        Assert.Equal(1, MultiChartHitTester.Nearest(Layout, 140)!.ColumnIndex);
        Assert.Equal(2, MultiChartHitTester.Nearest(Layout, 160)!.ColumnIndex);
        Assert.Equal(0, MultiChartHitTester.Nearest(Layout, 50)!.ColumnIndex);
        Assert.Equal(0, MultiChartHitTester.Nearest(Layout, -500)!.ColumnIndex);
        Assert.Equal(3, MultiChartHitTester.Nearest(Layout, 900)!.ColumnIndex);
    }

    [Fact]
    public void Readings_CarryLastValue_NullBeforeStartOrEmpty()
    {
        var hit = MultiChartHitTester.Nearest(Layout, 100)!;

        Assert.Equal((Day0.AddDays(10), 100.0), (hit.Date, hit.X));
        Assert.Equal(4, hit.Readings.Count);
        Assert.Equal(Day0, hit.Readings[0]!.Value.Date);         // valeur reportée (pas de point au jour 10)
        Assert.Equal(0, hit.Readings[1]!.Value.Percent);
        Assert.Null(hit.Readings[2]);                            // commence plus tard
        Assert.Null(hit.Readings[3]);                            // série vide
    }

    [Fact]
    public void At_ClampsIndex()
    {
        Assert.Equal(0, MultiChartHitTester.At(Layout, -3)!.ColumnIndex);
        var last = MultiChartHitTester.At(Layout, 99)!;
        Assert.Equal(3, last.ColumnIndex);
        Assert.Equal([3.0, 5.0, 0.0], last.Readings.Take(3).Select(r => r!.Value.Percent));
    }

    [Fact]
    public void EmptyLayoutOrNaN_GivesNull()
    {
        var empty = MultiChartLayout.Empty(300, 100, 2);

        Assert.Null(MultiChartHitTester.Nearest(empty, 10));
        Assert.Null(MultiChartHitTester.At(empty, 0));
        Assert.Null(MultiChartHitTester.Nearest(Layout, double.NaN));
    }
}
