using xRate.Presentation.Imaging.Text;

namespace xRate.Presentation.Tests.Imaging.Text;

/// <summary>
/// Test rasterizer: each text is a solid, fully opaque box (0.55 em per character, 1.2 em high, ascent 0.95 em), so
/// the pixels under a drawn text are exactly its color. <see cref="Fails"/>: texts for which it returns null.
/// </summary>
internal sealed class FakeTextRasterizer : ITextRasterizer
{
    public Func<string, bool> Fails { get; init; } = _ => false;

    public List<(string Text, double PixelSize, TextWeight Weight)> Calls { get; } = [];

    public TextMask? Rasterize(string text, double pixelSize, TextWeight weight)
    {
        Calls.Add((text, pixelSize, weight));
        if (Fails(text)) return null;
        int width = Math.Max(1, (int)Math.Round(text.Length * pixelSize * 0.55));
        int height = Math.Max(1, (int)Math.Round(pixelSize * 1.2));
        int ascent = (int)Math.Round(pixelSize * 0.95);
        var alpha = new byte[width * height];
        Array.Fill(alpha, (byte)255);
        return new TextMask(width, height, originX: 0, baseline: ascent, advance: width, alpha);
    }
}
