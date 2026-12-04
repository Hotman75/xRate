using xRate.Core.Settings;

namespace xRate.Presentation.Windowing;

/// <summary>Screen rectangle in physical pixels (top-left corner position + size).</summary>
public readonly record struct ScreenRect(int X, int Y, int Width, int Height)
{
    public int Right => X + Width;
    public int Bottom => Y + Height;

    /// <summary>True if the width or height is zero or negative.</summary>
    public bool IsEmpty => Width <= 0 || Height <= 0;

    /// <summary>Area of the intersection with <paramref name="other"/> (0 if disjoint).</summary>
    public long IntersectionArea(ScreenRect other)
    {
        long w = Math.Min(Right, other.Right) - Math.Max(X, other.X);
        long h = Math.Min(Bottom, other.Bottom) - Math.Max(Y, other.Y);
        return w > 0 && h > 0 ? w * h : 0;
    }

    public static ScreenRect FromPlacement(WindowPlacement placement)
    {
        ArgumentNullException.ThrowIfNull(placement);
        return new ScreenRect(placement.X, placement.Y, placement.Width, placement.Height);
    }

    public WindowPlacement ToPlacement() => new() { X = X, Y = Y, Width = Width, Height = Height };
}
