namespace xRate.Presentation.Imaging.Text;

/// <summary>
/// Turns a line of text into an anti-aliased coverage mask (<see cref="TextMask"/>), so the pure hero renderer can draw
/// text without a font engine of its own. The extension implements it over GDI; tests use a fake. Implementations
/// must be thread-safe and never throw: null when the text cannot be drawn.
/// </summary>
public interface ITextRasterizer
{
    /// <summary>Mask of <paramref name="text"/> at <paramref name="pixelSize"/> (em size, in pixels); null on failure.</summary>
    TextMask? Rasterize(string text, double pixelSize, TextWeight weight);
}
