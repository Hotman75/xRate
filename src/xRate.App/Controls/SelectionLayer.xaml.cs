using System;
using System.Numerics;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using Windows.Foundation;

namespace xRate.App.Controls;

/// <summary>
/// Zoom selection band of a chart plot area (phase 11 §3.3): filled band between two X, vertical edges, bubble with
/// the dates above it (kept inside the plot). Purely visual; the owning chart calls <see cref="Show"/> while the band
/// moves and <see cref="Hide"/> when it ends.
/// </summary>
public sealed partial class SelectionLayer : UserControl
{
    // Same bubble placement as the hover badge of HistoryChart (bottom of the bubble on this line).
    private const double BubbleBaseline = 26;

    public SelectionLayer()
    {
        InitializeComponent();
    }

    /// <summary>Band visible.</summary>
    public bool IsShown => Visibility == Visibility.Visible;

    /// <summary>
    /// Shows the band from <paramref name="x1"/> to <paramref name="x2"/> (plot coordinates), from <paramref name="top"/>
    /// to <paramref name="bottom"/>, with <paramref name="text"/> in the bubble; <paramref name="width"/> bounds the bubble.
    /// </summary>
    public void Show(double x1, double x2, double top, double bottom, double width, string text)
    {
        double left = Math.Round(Math.Min(x1, x2)), right = Math.Round(Math.Max(x1, x2));
        double height = Math.Max(0, bottom - top);

        Band.Width = Math.Max(0, right - left);
        Band.Height = height;
        Band.Translation = new Vector3((float)left, (float)top, 0);

        PlaceEdge(LeftEdge, left + 0.75, top, bottom);
        PlaceEdge(RightEdge, right - 0.75, top, bottom);

        BubbleText.Text = text ?? string.Empty;
        Bubble.Measure(new Size(double.PositiveInfinity, double.PositiveInfinity));
        double bw = Bubble.DesiredSize.Width, bh = Bubble.DesiredSize.Height;
        double bx = Math.Clamp((left + right) / 2 - bw / 2, 0, Math.Max(0, width - bw));
        Bubble.Translation = new Vector3((float)Math.Round(bx), (float)Math.Max(0, BubbleBaseline - bh), 0);

        Visibility = Visibility.Visible;
    }

    /// <summary>Hides the band.</summary>
    public void Hide() => Visibility = Visibility.Collapsed;

    private static void PlaceEdge(Microsoft.UI.Xaml.Shapes.Line edge, double x, double top, double bottom)
    {
        edge.X1 = edge.X2 = x;
        edge.Y1 = top;
        edge.Y2 = Math.Max(top, bottom);
    }
}
