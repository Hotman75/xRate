using System;
using System.Diagnostics;
using System.Runtime.InteropServices;
using xRate.Presentation.Imaging.Text;

namespace xRateExt.Imaging;

/// <summary>
/// <see cref="ITextRasterizer"/> over GDI: the text is drawn white on black, grayscale anti-aliased (no ClearType, so
/// the mask is color free), into a 32 bpp DIB section of a memory DC, and its luminance read back as coverage. Font:
/// "Segoe UI Variable Display" when it has every glyph of the text, otherwise "Segoe UI" (whose GDI font linking covers
/// Japanese and Chinese). Each call uses its own DC: thread-safe. Never throws: null on any failure.
/// </summary>
internal sealed class GdiTextRasterizer : ITextRasterizer
{
    private const string DisplayFace = "Segoe UI Variable Display";
    private const string FallbackFace = "Segoe UI";

    /// <summary>Shared instance (stateless).</summary>
    public static GdiTextRasterizer Instance { get; } = new();

    public TextMask? Rasterize(string text, double pixelSize, TextWeight weight)
    {
        if (string.IsNullOrEmpty(text) || !double.IsFinite(pixelSize) || pixelSize < 1 || pixelSize > 1000) return null;

        nint dc = 0, font = 0, oldFont = 0, bitmap = 0, oldBitmap = 0;
        try
        {
            dc = GdiNative.CreateCompatibleDC(0);
            if (dc == 0) return null;

            int emHeight = -(int)Math.Round(pixelSize);
            font = CreateFont(dc, emHeight, weight, text);
            if (font == 0) return null;
            oldFont = GdiNative.SelectObject(dc, font);

            if (!GdiNative.GetTextMetrics(dc, out GdiNative.TextMetric metric)) return null;
            if (!GdiNative.GetTextExtentPoint32(dc, text, text.Length, out GdiNative.Size extent)) return null;

            // Room for glyphs overhanging their advance (anti-aliasing fringe, slanted strokes).
            int padX = (int)Math.Ceiling(pixelSize * 0.2) + 2;
            const int PadY = 1;
            int width = extent.Cx + 2 * padX;
            int height = metric.Height + 2 * PadY;
            if (width <= 0 || height <= 0 || (long)width * height > 4_000_000) return null;

            var header = new GdiNative.BitmapInfoHeader
            {
                Size = (uint)Marshal.SizeOf<GdiNative.BitmapInfoHeader>(),
                Width = width,
                Height = -height, // top-down rows
                Planes = 1,
                BitCount = 32,
                Compression = GdiNative.BiRgb,
            };
            bitmap = GdiNative.CreateDIBSection(dc, in header, GdiNative.DibRgbColors, out nint bits, 0, 0);
            if (bitmap == 0 || bits == 0) return null;
            oldBitmap = GdiNative.SelectObject(dc, bitmap);

            var pixels = new int[width * height];
            Marshal.Copy(pixels, 0, bits, pixels.Length); // black background
            // White on black: luminance is coverage. CLR_INVALID / 0 only on an invalid DC, already ruled out above.
            _ = GdiNative.SetBkMode(dc, GdiNative.Transparent);
            _ = GdiNative.SetTextColor(dc, 0x00FFFFFF);
            if (!GdiNative.TextOut(dc, padX, PadY, text, text.Length)) return null;
            GdiNative.GdiFlush();
            Marshal.Copy(bits, pixels, 0, pixels.Length);

            var alpha = new byte[pixels.Length];
            for (int i = 0; i < pixels.Length; i++)
            {
                int bgr = pixels[i];
                int r = (bgr >> 16) & 0xFF, g = (bgr >> 8) & 0xFF, b = bgr & 0xFF;
                alpha[i] = (byte)Math.Max(r, Math.Max(g, b));
            }
            return new TextMask(width, height, padX, PadY + metric.Ascent, extent.Cx, alpha);
        }
#pragma warning disable CA1031 // Decoration: a failure gives a hero without text, never a crash.
        catch (Exception ex)
#pragma warning restore CA1031
        {
            Debug.WriteLine($"GdiTextRasterizer failed: {ex.Message}");
            return null;
        }
        finally
        {
            if (oldBitmap != 0) GdiNative.SelectObject(dc, oldBitmap);
            if (bitmap != 0) GdiNative.DeleteObject(bitmap);
            if (oldFont != 0) GdiNative.SelectObject(dc, oldFont);
            if (font != 0) GdiNative.DeleteObject(font);
            if (dc != 0) GdiNative.DeleteDC(dc);
        }
    }

    /// <summary>The display face when it is installed and has every glyph of <paramref name="text"/>; otherwise the fallback face.</summary>
    private static nint CreateFont(nint dc, int emHeight, TextWeight weight, string text)
    {
        nint display = NewFont(emHeight, weight, DisplayFace);
        if (display != 0)
        {
            nint previous = GdiNative.SelectObject(dc, display);
            bool usable = FaceIs(dc, DisplayFace) && HasAllGlyphs(dc, text);
            GdiNative.SelectObject(dc, previous);
            if (usable) return display;
            GdiNative.DeleteObject(display);
        }
        return NewFont(emHeight, weight, FallbackFace);
    }

    private static nint NewFont(int emHeight, TextWeight weight, string face) =>
        GdiNative.CreateFont(
            emHeight, 0, 0, 0, (int)weight, 0, 0, 0, GdiNative.DefaultCharset, GdiNative.OutTtOnlyPrecis,
            GdiNative.ClipDefaultPrecis, GdiNative.AntialiasedQuality, GdiNative.DefaultPitch, face);

    /// <summary>True when the font mapper picked <paramref name="face"/> itself (not a substitute).</summary>
    private static bool FaceIs(nint dc, string face)
    {
        var buffer = new char[64];
        int length = GdiNative.GetTextFace(dc, buffer.Length, buffer);
        if (length <= 0) return false;
        string actual = new string(buffer, 0, Math.Min(length, buffer.Length)).TrimEnd('\0');
        return string.Equals(actual, face, StringComparison.OrdinalIgnoreCase);
    }

    private static bool HasAllGlyphs(nint dc, string text)
    {
        var glyphs = new ushort[text.Length];
        if (GdiNative.GetGlyphIndices(dc, text, text.Length, glyphs, GdiNative.GgiMarkNonexistingGlyphs) == uint.MaxValue) return false;
        foreach (ushort glyph in glyphs)
        {
            if (glyph == GdiNative.MissingGlyph) return false;
        }
        return true;
    }
}
