namespace xRate.Presentation.Imaging;

/// <summary>Pixel rectangle [X, X + Width) × [Y, Y + Height).</summary>
public readonly record struct PixelRect(int X, int Y, int Width, int Height)
{
    public int Right => X + Width;

    public int Bottom => Y + Height;

    /// <summary>True when the two rectangles share at least one pixel.</summary>
    public bool Intersects(PixelRect other) => X < other.Right && other.X < Right && Y < other.Bottom && other.Y < Bottom;
}
