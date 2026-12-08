namespace xRate.Presentation.Imaging.Text;

/// <summary>
/// Coverage mask of one line of text: <see cref="Width"/> × <see cref="Height"/> alpha bytes (row-major, 0 = empty,
/// 255 = fully covered). The pen origin of the line is at (<see cref="OriginX"/>, <see cref="Baseline"/>) in the mask;
/// <see cref="Advance"/> is the advance width of the text from that origin.
/// </summary>
public sealed class TextMask
{
    private readonly byte[] _alpha;

    /// <exception cref="ArgumentOutOfRangeException">Non-positive size or wrong buffer length.</exception>
    public TextMask(int width, int height, int originX, int baseline, int advance, byte[] alpha)
    {
        ArgumentOutOfRangeException.ThrowIfNegativeOrZero(width);
        ArgumentOutOfRangeException.ThrowIfNegativeOrZero(height);
        ArgumentNullException.ThrowIfNull(alpha);
        ArgumentOutOfRangeException.ThrowIfNotEqual(alpha.Length, width * height, nameof(alpha));
        Width = width;
        Height = height;
        OriginX = originX;
        Baseline = baseline;
        Advance = Math.Max(0, advance);
        _alpha = alpha;
    }

    public int Width { get; }

    public int Height { get; }

    /// <summary>X of the pen origin in the mask (room for glyphs overhanging to the left).</summary>
    public int OriginX { get; }

    /// <summary>Y of the baseline in the mask.</summary>
    public int Baseline { get; }

    /// <summary>Advance width of the text, in pixels.</summary>
    public int Advance { get; }

    /// <summary>Coverage of pixel (<paramref name="x"/>, <paramref name="y"/>) of the mask, 0 to 255.</summary>
    public byte AlphaAt(int x, int y) => _alpha[y * Width + x];

    /// <summary>
    /// Smallest box holding every covered pixel, relative to the pen origin (x from <see cref="OriginX"/>, y from
    /// <see cref="Baseline"/>; above the baseline is negative); null for a blank mask.
    /// </summary>
    public (int Left, int Top, int Right, int Bottom)? InkBounds()
    {
        int left = int.MaxValue, top = int.MaxValue, right = int.MinValue, bottom = int.MinValue;
        for (int y = 0; y < Height; y++)
        {
            for (int x = 0; x < Width; x++)
            {
                if (_alpha[y * Width + x] == 0) continue;
                left = Math.Min(left, x);
                right = Math.Max(right, x + 1);
                top = Math.Min(top, y);
                bottom = Math.Max(bottom, y + 1);
            }
        }
        return left == int.MaxValue ? null : (left - OriginX, top - Baseline, right - OriginX, bottom - Baseline);
    }
}
