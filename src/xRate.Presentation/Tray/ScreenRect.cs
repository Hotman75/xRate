namespace xRate.Presentation.Tray;

/// <summary>Rectangle in screen pixels (monitor bounds, work area, window size).</summary>
public readonly record struct ScreenRect(int Left, int Top, int Width, int Height)
{
    /// <summary>Right edge (exclusive).</summary>
    public int Right => Left + Width;

    /// <summary>Bottom edge (exclusive).</summary>
    public int Bottom => Top + Height;
}
