using System.Globalization;
using System.Text;

namespace xRate.Core.Charting;

/// <summary>Path mini-language (SVG / XAML "M … C …") of a chart, invariant culture, same format as the reference design.</summary>
public static class ChartPathMarkup
{
    /// <summary>Open figure of the curve; empty string when there is no point.</summary>
    public static string Line(ChartPath path, int decimals = 2)
    {
        ArgumentNullException.ThrowIfNull(path);
        return AppendLine(new StringBuilder(), path, decimals).ToString();
    }

    /// <summary>Closed figure of the filled area (curve, down to the baseline, back, close); empty string when there is no point.</summary>
    public static string Area(ChartLayout layout, int decimals = 2)
    {
        ArgumentNullException.ThrowIfNull(layout);
        if (layout.Path.Line.Count == 0) return string.Empty;
        var sb = AppendLine(new StringBuilder(), layout.Path, decimals);
        foreach (var p in layout.AreaClosing)
            sb.Append(" L").Append(Format(p, decimals));
        return sb.Append(" Z").ToString();
    }

    private static StringBuilder AppendLine(StringBuilder sb, ChartPath path, int decimals)
    {
        if (path.Line.Count == 0) return sb;
        sb.Append('M').Append(Format(path.Line[0], decimals));
        foreach (var (c1, c2, end) in path.Beziers)
        {
            sb.Append(" C").Append(Format(c1, decimals))
              .Append(' ').Append(Format(c2, decimals))
              .Append(' ').Append(Format(end, decimals));
        }
        return sb;
    }

    private static string Format(ChartPoint p, int decimals)
    {
        string f = "F" + decimals.ToString(CultureInfo.InvariantCulture);
        return p.X.ToString(f, CultureInfo.InvariantCulture) + "," + p.Y.ToString(f, CultureInfo.InvariantCulture);
    }
}
