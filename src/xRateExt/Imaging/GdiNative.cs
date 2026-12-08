using System.Runtime.InteropServices;

namespace xRateExt.Imaging;

/// <summary>
/// GDI functions used to rasterize the hero caption (<see cref="GdiTextRasterizer"/>). Source-generated P/Invokes
/// (<see cref="LibraryImportAttribute"/>), blittable signatures only: no runtime marshalling, AOT-safe.
/// </summary>
internal static partial class GdiNative
{
    private const string Gdi32 = "gdi32.dll";

    public const int FwRegular = 400;
    public const uint DefaultCharset = 1;
    public const uint OutTtOnlyPrecis = 7;
    public const uint ClipDefaultPrecis = 0;
    public const uint AntialiasedQuality = 4;
    public const uint DefaultPitch = 0;
    public const int Transparent = 1;
    public const uint DibRgbColors = 0;
    public const uint BiRgb = 0;
    public const uint GgiMarkNonexistingGlyphs = 1;
    public const ushort MissingGlyph = 0xFFFF;

    [LibraryImport(Gdi32)]
    public static partial nint CreateCompatibleDC(nint hdc);

    [LibraryImport(Gdi32)]
    [return: MarshalAs(UnmanagedType.Bool)]
    public static partial bool DeleteDC(nint hdc);

    [LibraryImport(Gdi32, EntryPoint = "CreateFontW", StringMarshalling = StringMarshalling.Utf16)]
    public static partial nint CreateFont(
        int height, int width, int escapement, int orientation, int weight, uint italic, uint underline, uint strikeOut,
        uint charSet, uint outPrecision, uint clipPrecision, uint quality, uint pitchAndFamily, string faceName);

    [LibraryImport(Gdi32)]
    public static partial nint SelectObject(nint hdc, nint obj);

    [LibraryImport(Gdi32)]
    [return: MarshalAs(UnmanagedType.Bool)]
    public static partial bool DeleteObject(nint obj);

    [LibraryImport(Gdi32, EntryPoint = "GetTextMetricsW")]
    [return: MarshalAs(UnmanagedType.Bool)]
    public static partial bool GetTextMetrics(nint hdc, out TextMetric metric);

    [LibraryImport(Gdi32, EntryPoint = "GetTextFaceW", StringMarshalling = StringMarshalling.Utf16)]
    public static partial int GetTextFace(nint hdc, int count, [Out] char[] faceName);

    [LibraryImport(Gdi32, EntryPoint = "GetTextExtentPoint32W", StringMarshalling = StringMarshalling.Utf16)]
    [return: MarshalAs(UnmanagedType.Bool)]
    public static partial bool GetTextExtentPoint32(nint hdc, string text, int count, out Size size);

    [LibraryImport(Gdi32, EntryPoint = "GetGlyphIndicesW", StringMarshalling = StringMarshalling.Utf16)]
    public static partial uint GetGlyphIndices(nint hdc, string text, int count, [Out] ushort[] glyphs, uint flags);

    [LibraryImport(Gdi32)]
    public static partial nint CreateDIBSection(nint hdc, in BitmapInfoHeader header, uint usage, out nint bits, nint section, uint offset);

    [LibraryImport(Gdi32)]
    public static partial uint SetTextColor(nint hdc, uint color);

    [LibraryImport(Gdi32)]
    public static partial int SetBkMode(nint hdc, int mode);

    [LibraryImport(Gdi32, EntryPoint = "TextOutW", StringMarshalling = StringMarshalling.Utf16)]
    [return: MarshalAs(UnmanagedType.Bool)]
    public static partial bool TextOut(nint hdc, int x, int y, string text, int count);

    [LibraryImport(Gdi32)]
    [return: MarshalAs(UnmanagedType.Bool)]
    public static partial bool GdiFlush();

    /// <summary>SIZE.</summary>
    [StructLayout(LayoutKind.Sequential)]
    public struct Size
    {
        public int Cx;
        public int Cy;
    }

    /// <summary>TEXTMETRICW (WCHAR fields as ushort: blittable).</summary>
    [StructLayout(LayoutKind.Sequential)]
    public struct TextMetric
    {
        public int Height;
        public int Ascent;
        public int Descent;
        public int InternalLeading;
        public int ExternalLeading;
        public int AveCharWidth;
        public int MaxCharWidth;
        public int Weight;
        public int Overhang;
        public int DigitizedAspectX;
        public int DigitizedAspectY;
        public ushort FirstChar;
        public ushort LastChar;
        public ushort DefaultChar;
        public ushort BreakChar;
        public byte Italic;
        public byte Underlined;
        public byte StruckOut;
        public byte PitchAndFamily;
        public byte CharSet;
    }

    /// <summary>BITMAPINFOHEADER (a 32 bpp BI_RGB DIB needs no color table).</summary>
    [StructLayout(LayoutKind.Sequential)]
    public struct BitmapInfoHeader
    {
        public uint Size;
        public int Width;
        public int Height;
        public ushort Planes;
        public ushort BitCount;
        public uint Compression;
        public uint SizeImage;
        public int XPelsPerMeter;
        public int YPelsPerMeter;
        public uint ClrUsed;
        public uint ClrImportant;
    }
}
