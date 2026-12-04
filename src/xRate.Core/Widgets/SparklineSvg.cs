using System.Globalization;
using System.Text;
using xRate.Core.Charting;
using xRate.Core.History;

namespace xRate.Core.Widgets;

/// <summary>
/// 7-day sparkline as SVG, encoded as a data-URI for an Adaptive Card (ported from the widget prototype),
/// in the style of the reference design: brand blue line, light area underneath, dot on the last value.
/// </summary>
public static class SparklineSvg
{
    /// <summary>Brand blue of the reference design on the dark widget board.</summary>
    public const string BrandColor = "#4CA8FF";

    public const int Width = 64;
    public const int Height = 24;

    private const double Inset = 2.5; // room for the stroke and the end dot

    /// <summary>
    /// SVG of <paramref name="values"/> (at least 2), scaled to the min/max of the values.
    /// <paramref name="strokeColor"/> must match <c>#RRGGBB</c>; any other value is replaced by <see cref="BrandColor"/>.
    /// </summary>
    public static string Build(IReadOnlyList<double> values, string strokeColor, bool fill = true, bool dot = true)
    {
        ArgumentNullException.ThrowIfNull(values);
        ArgumentException.ThrowIfNullOrWhiteSpace(strokeColor);
        if (values.Count < 2) throw new ArgumentException("At least two values are needed.", nameof(values));
        if (!IsHexColor(strokeColor)) strokeColor = BrandColor; // never inject arbitrary text into the SVG

        double min = values.Min();
        double max = values.Max();
        double range = max - min == 0 ? 1 : max - min;

        var points = new StringBuilder();
        double lastX = 0, lastY = 0;
        for (int i = 0; i < values.Count; i++)
        {
            lastX = Inset + i * (Width - 2 * Inset) / (values.Count - 1);
            lastY = Height - Inset - (values[i] - min) / range * (Height - 2 * Inset);
            if (i > 0) points.Append(' ');
            points.Append(CultureInfo.InvariantCulture, $"{lastX:0.#},{lastY:0.#}");
        }
        string line = points.ToString();

        var svg = new StringBuilder();
        svg.Append(CultureInfo.InvariantCulture,
            $"<svg xmlns=\"http://www.w3.org/2000/svg\" width=\"{Width}\" height=\"{Height}\" viewBox=\"0 0 {Width} {Height}\">");
        if (fill)
        {
            svg.Append(CultureInfo.InvariantCulture,
                $"<polygon fill=\"{strokeColor}\" fill-opacity=\"0.16\" stroke=\"none\" points=\"{Inset:0.#},{Height} {line} {lastX:0.#},{Height}\"/>");
        }
        svg.Append(CultureInfo.InvariantCulture,
            $"<polyline fill=\"none\" stroke=\"{strokeColor}\" stroke-width=\"1.6\" stroke-linecap=\"round\" stroke-linejoin=\"round\" points=\"{line}\"/>");
        if (dot)
        {
            svg.Append(CultureInfo.InvariantCulture, $"<circle cx=\"{lastX:0.#}\" cy=\"{lastY:0.#}\" r=\"2\" fill=\"{strokeColor}\"/>");
        }
        svg.Append("</svg>");
        return svg.ToString();
    }

    /// <summary>Base64 data-URI of the sparkline of <paramref name="series"/>; empty with fewer than 2 valid points.</summary>
    public static string DataUriOf(RateSeries? series, string strokeColor)
    {
        if (series is null) return string.Empty;
        var points = SeriesSanitizer.CleanPoints(series.Points);
        if (points.Count < 2) return string.Empty;
        return ToBase64DataUri(Build(points.ConvertAll(p => p.Rate), strokeColor));
    }

    /// <summary>True for <c>^#[0-9A-Fa-f]{6}$</c>.</summary>
    internal static bool IsHexColor(string color) =>
        color.Length == 7 && color[0] == '#' && !color.AsSpan(1).ContainsAnyExcept(HexDigits);

    private static readonly System.Buffers.SearchValues<char> HexDigits =
        System.Buffers.SearchValues.Create("0123456789ABCDEFabcdef");

    public static string ToBase64DataUri(string svg) =>
        "data:image/svg+xml;base64," + Convert.ToBase64String(Encoding.UTF8.GetBytes(svg));

    public static string ToUtf8DataUri(string svg) =>
        "data:image/svg+xml;utf8," + Uri.EscapeDataString(svg);
}
