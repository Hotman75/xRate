using System.Buffers.Binary;
using System.IO.Compression;
using System.Text;
using xRate.Presentation.Imaging;

namespace xRate.Presentation.Tests.Imaging;

/// <summary>Independent PNG reader for the tests: checks the structure and every chunk CRC, inflates and unfilters RGBA8.</summary>
internal static class PngTestDecoder
{
    public sealed record Chunk(string Type, byte[] Data);

    public sealed record Image(int Width, int Height, byte[] Rgba, IReadOnlyList<Chunk> Chunks)
    {
        public RgbaColor Pixel(int x, int y)
        {
            int i = (y * Width + x) * 4;
            return new RgbaColor(Rgba[i], Rgba[i + 1], Rgba[i + 2], Rgba[i + 3]);
        }
    }

    /// <summary>Chunks of <paramref name="png"/>; throws when the signature, a length or a CRC is wrong.</summary>
    public static List<Chunk> ReadChunks(byte[] png)
    {
        if (!png.AsSpan(0, 8).SequenceEqual(PngEncoder.Signature)) throw new InvalidDataException("Bad signature.");
        var chunks = new List<Chunk>();
        int offset = 8;
        while (offset < png.Length)
        {
            int length = BinaryPrimitives.ReadInt32BigEndian(png.AsSpan(offset));
            string type = Encoding.ASCII.GetString(png, offset + 4, 4);
            byte[] data = png.AsSpan(offset + 8, length).ToArray();
            uint stored = BinaryPrimitives.ReadUInt32BigEndian(png.AsSpan(offset + 8 + length));
            uint actual = ReferenceCrc(png.AsSpan(offset + 4, length + 4));
            if (stored != actual) throw new InvalidDataException($"Bad CRC in {type}.");
            chunks.Add(new Chunk(type, data));
            offset += 12 + length;
        }
        if (offset != png.Length) throw new InvalidDataException("Trailing bytes.");
        return chunks;
    }

    /// <summary>Full decode of an 8-bit RGBA, non-interlaced PNG.</summary>
    public static Image Decode(byte[] png)
    {
        var chunks = ReadChunks(png);
        var header = chunks[0];
        if (header.Type != "IHDR" || header.Data.Length != 13) throw new InvalidDataException("IHDR must come first.");
        int width = BinaryPrimitives.ReadInt32BigEndian(header.Data);
        int height = BinaryPrimitives.ReadInt32BigEndian(header.Data.AsSpan(4));
        if (header.Data[8] != 8 || header.Data[9] != 6 || header.Data[12] != 0) throw new InvalidDataException("Not RGBA8.");

        using var compressed = new MemoryStream();
        foreach (var c in chunks.Where(c => c.Type == "IDAT")) compressed.Write(c.Data);
        compressed.Position = 0;
        using var raw = new MemoryStream();
        using (var zlib = new ZLibStream(compressed, CompressionMode.Decompress)) zlib.CopyTo(raw);
        byte[] filtered = raw.ToArray();

        int stride = width * 4;
        if (filtered.Length != (stride + 1) * height) throw new InvalidDataException("Bad IDAT size.");
        var rgba = new byte[stride * height];
        for (int y = 0; y < height; y++)
        {
            byte type = filtered[y * (stride + 1)];
            for (int i = 0; i < stride; i++)
            {
                int left = i >= 4 ? rgba[y * stride + i - 4] : 0;
                int up = y > 0 ? rgba[(y - 1) * stride + i] : 0;
                int upLeft = i >= 4 && y > 0 ? rgba[(y - 1) * stride + i - 4] : 0;
                int predictor = type switch
                {
                    0 => 0,
                    1 => left,
                    2 => up,
                    3 => (left + up) / 2,
                    4 => Paeth(left, up, upLeft),
                    _ => throw new InvalidDataException($"Bad filter {type}."),
                };
                rgba[y * stride + i] = (byte)(filtered[y * (stride + 1) + 1 + i] + predictor);
            }
        }
        return new Image(width, height, rgba, chunks);
    }

    private static int Paeth(int a, int b, int c)
    {
        int p = a + b - c, pa = Math.Abs(p - a), pb = Math.Abs(p - b), pc = Math.Abs(p - c);
        return pa <= pb && pa <= pc ? a : pb <= pc ? b : c;
    }

    /// <summary>Bitwise CRC-32 (no table), independent from the encoder's implementation.</summary>
    private static uint ReferenceCrc(ReadOnlySpan<byte> data)
    {
        uint crc = 0xFFFFFFFF;
        foreach (byte b in data)
        {
            crc ^= b;
            for (int k = 0; k < 8; k++) crc = (crc & 1) != 0 ? (crc >> 1) ^ 0xEDB88320 : crc >> 1;
        }
        return ~crc;
    }
}
