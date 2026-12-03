using Microsoft.UI.Xaml.Media;
using Microsoft.UI.Xaml.Shapes;

namespace xRate.App.Controls;

/// <summary>
/// Stroke patterns of the Compare series in contrast themes (phase 11 §3.4), shared by the chart and the chip swatches:
/// series 1 solid, 2 dashes "8 4", 3 dots "1.5 4" with round caps, 4 dash-dot "8 3 1.5 3" (px, for a 2 px stroke).
/// Outside contrast themes every stroke is solid (colors tell the series apart).
/// </summary>
internal static class ComparisonStrokeStyle
{
    // StrokeDashArray is in stroke thickness units: the px patterns above divided by 2.
    private static readonly double[][] Dashes = [[], [4, 2], [0.75, 2], [4, 1.5, 0.75, 1.5]];

    /// <summary>Applies the pattern of series <paramref name="index"/> (0-3) to <paramref name="shape"/> (2 px stroke expected).</summary>
    public static void Apply(Shape shape, int index, bool contrast)
    {
        var collection = new DoubleCollection(); // one collection per shape (not shareable)
        if (contrast && index >= 0 && index < Dashes.Length)
        {
            foreach (double d in Dashes[index]) collection.Add(d);
        }
        shape.StrokeDashArray = collection;
        // Dots need round caps to show as dots; dashes keep flat ends (exact pattern).
        shape.StrokeDashCap = index == 2 ? PenLineCap.Round : PenLineCap.Flat;
    }
}
