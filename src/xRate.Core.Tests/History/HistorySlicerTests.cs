using xRate.Core.History;

namespace xRate.Core.Tests.History;

public class HistorySlicerTests
{
    private static DateOnly D(int day) => new(2026, 11, day);

    private static List<HistoryPointDto> Points(params int[] days) =>
        [.. days.Select(d => new HistoryPointDto { Date = D(d), Rate = d })];

    [Fact]
    public void PointOnStart_NoCarriedPoint() =>
        Assert.Equal([23.0, 24.0], HistorySlicer.Slice(Points(20, 23, 24), D(23)).Select(p => p.Rate));

    [Fact]
    public void NoPointOnStart_PrependsLastEarlierPoint() =>
        Assert.Equal([21.0, 24.0], HistorySlicer.Slice(Points(20, 21, 24), D(23)).Select(p => p.Rate));

    [Fact]
    public void OnlyEarlierPoints_ReturnsLastOne() =>
        Assert.Equal([21.0], HistorySlicer.Slice(Points(20, 21), D(23)).Select(p => p.Rate));

    [Fact]
    public void Empty_ReturnsEmpty() =>
        Assert.Empty(HistorySlicer.Slice([], D(23)));
}
