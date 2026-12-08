namespace xRate.Presentation.Imaging;

/// <summary>Straight (non-premultiplied) 8-bit RGBA color.</summary>
public readonly record struct RgbaColor(byte R, byte G, byte B, byte A = 255)
{
    /// <summary>Fully transparent black.</summary>
    public static RgbaColor Transparent => new(0, 0, 0, 0);

    /// <summary>Color from a 0xRRGGBB value with an opacity in [0, 1].</summary>
    public static RgbaColor FromRgb(uint rgb, double opacity = 1) =>
        new((byte)(rgb >> 16), (byte)(rgb >> 8), (byte)rgb, ToByte(opacity));

    /// <summary>Same color with its alpha multiplied by <paramref name="opacity"/> (clamped to [0, 1]).</summary>
    public RgbaColor WithOpacity(double opacity) => this with { A = ToByte(A / 255.0 * opacity) };

    private static byte ToByte(double unit) => (byte)Math.Round(Math.Clamp(unit, 0, 1) * 255);
}
