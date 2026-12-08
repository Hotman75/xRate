using xRate.Core.Charting;

namespace xRate.Presentation.Imaging;

/// <summary>Result of <see cref="PairHeroRenderer.Compose"/>: the drawn canvas and its geometry.</summary>
/// <param name="Raster">Drawn canvas.</param>
/// <param name="Line">Flattened curve (empty for the banner).</param>
/// <param name="LastPoint">Center of the final dot (null for the banner).</param>
/// <param name="Direction">Trend of the series (Flat for the banner and single points).</param>
/// <param name="IsBanner">True when no series could be drawn.</param>
internal sealed record HeroScene(
    SparklineRaster Raster, IReadOnlyList<ChartPoint> Line, ChartPoint? LastPoint, TrendDirection Direction, bool IsBanner)
{
    /// <summary>Boxes of the drawn caption; null when the hero has no text.</summary>
    public HeroTextLayout? Text { get; init; }
}
