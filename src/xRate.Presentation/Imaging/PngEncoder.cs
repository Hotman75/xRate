using System.Buffers.Binary;
using System.IO.Compression;

namespace xRate.Presentation.Imaging;

/// <summary>
/// Minimal PNG writer: 8-bit RGBA, non-interlaced; signature, IHDR, one IDAT (zlib via <see cref="ZLibStream"/>), IEND.
/// Each scanline gets the adaptive filter of the PNG specification's heuristic (smallest sum of absolute differences).
/// Deterministic for a given runtime. No reflection, trim/AOT safe.
/// </summary>
public static class PngEncoder
{
    /// <summary>The 8-byte PNG file signature.</summary>
    public static ReadOnlySpan<byte> Signature => [0x89, 0x50, 0x4E, 0x47, 0x0D, 0x0A, 0x1A, 0x0A];

    private const int BytesPerPixel = 4;

    /// <summary>Encodes <paramref name="rgba"/> (row-major, top-down, 4 bytes per pixel, straight alpha) as a PNG file.</summary>
    /// <exception cref="ArgumentOutOfRangeException">Non-positive size.</exception>
    /// <exception cref="ArgumentException"><paramref name="rgba"/> is not width × height × 4 bytes long.</exception>
    public static byte[] Encode(ReadOnlySpan<byte> rgba, int width, int height)
    {
        ArgumentOutOfRangeException.ThrowIfNegativeOrZero(width);
        ArgumentOutOfRangeException.ThrowIfNegativeOrZero(height);
        long expected = (long)width * height * BytesPerPixel;
        if (rgba.Length != expected)
            throw new ArgumentException($"Expected {expected} bytes for {width}x{height} RGBA, got {rgba.Length}.", nameof(rgba));

        using var output = new MemoryStream();
        output.Write(Signature);

        Span<byte> header = stackalloc byte[13];
        BinaryPrimitives.WriteInt32BigEndian(header, width);
        BinaryPrimitives.WriteInt32BigEndian(header[4..], height);
        header[8] = 8;  // bit depth
        header[9] = 6;  // color type: truecolor with alpha
        header[10] = 0; // compression: deflate
        header[11] = 0; // filter method: adaptive
        header[12] = 0; // interlace: none
        WriteChunk(output, "IHDR"u8, header);

        WriteChunk(output, "IDAT"u8, Compress(FilterScanlines(rgba, width, height)));
        WriteChunk(output, "IEND"u8, []);
        return output.ToArray();
    }

    /// <summary>Filtered image data: for each row, one filter-type byte then the filtered bytes.</summary>
    internal static byte[] FilterScanlines(ReadOnlySpan<byte> rgba, int width, int height)
    {
        int stride = checked(width * BytesPerPixel);
        var filtered = new byte[checked((stride + 1) * height)];
        var candidate = new byte[stride];
        var best = new byte[stride];
        ReadOnlySpan<byte> previous = new byte[stride]; // the row above the first one is all zeros

        for (int y = 0; y < height; y++)
        {
            ReadOnlySpan<byte> row = rgba.Slice(y * stride, stride);
            byte bestType = 0;
            long bestScore = long.MaxValue;
            for (byte type = 0; type <= 4; type++)
            {
                long score = ApplyFilter(type, row, previous, candidate);
                if (score < bestScore)
                {
                    bestScore = score;
                    bestType = type;
                    candidate.CopyTo(best, 0);
                }
            }

            int offset = y * (stride + 1);
            filtered[offset] = bestType;
            best.CopyTo(filtered, offset + 1);
            previous = row;
        }
        return filtered;
    }

    /// <summary>Filters <paramref name="row"/> into <paramref name="output"/>; returns the sum of the bytes read as signed values.</summary>
    private static long ApplyFilter(byte type, ReadOnlySpan<byte> row, ReadOnlySpan<byte> previous, Span<byte> output)
    {
        long score = 0;
        for (int i = 0; i < row.Length; i++)
        {
            int left = i >= BytesPerPixel ? row[i - BytesPerPixel] : 0;
            int up = previous[i];
            int upLeft = i >= BytesPerPixel ? previous[i - BytesPerPixel] : 0;
            int predictor = type switch
            {
                1 => left,
                2 => up,
                3 => (left + up) >> 1,
                4 => Paeth(left, up, upLeft),
                _ => 0,
            };
            byte value = (byte)(row[i] - predictor);
            output[i] = value;
            score += Math.Abs((int)(sbyte)value); // int: |-128| overflows sbyte
        }
        return score;
    }

    /// <summary>Paeth predictor of the PNG specification.</summary>
    internal static int Paeth(int a, int b, int c)
    {
        int p = a + b - c;
        int pa = Math.Abs(p - a), pb = Math.Abs(p - b), pc = Math.Abs(p - c);
        if (pa <= pb && pa <= pc) return a;
        return pb <= pc ? b : c;
    }

    private static byte[] Compress(byte[] data)
    {
        using var buffer = new MemoryStream();
        using (var zlib = new ZLibStream(buffer, CompressionLevel.Optimal, leaveOpen: true))
            zlib.Write(data);
        return buffer.ToArray();
    }

    private static void WriteChunk(Stream output, ReadOnlySpan<byte> type, ReadOnlySpan<byte> data)
    {
        Span<byte> word = stackalloc byte[4];
        BinaryPrimitives.WriteInt32BigEndian(word, data.Length);
        output.Write(word);
        output.Write(type);
        output.Write(data);
        BinaryPrimitives.WriteUInt32BigEndian(word, Crc32.Append(Crc32.Compute(type), data));
        output.Write(word);
    }
}
