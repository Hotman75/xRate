using System.Buffers.Binary;

namespace xRate.Presentation.Tests.Store;

/// <summary>Lecture des dimensions d'un PNG depuis son en-tête (signature + chunk IHDR), sans décoder l'image.</summary>
internal static class PngHeader
{
    private static readonly byte[] Signature = [0x89, 0x50, 0x4E, 0x47, 0x0D, 0x0A, 0x1A, 0x0A];

    /// <summary>False si les 24 premiers octets ne sont pas ceux d'un PNG valide (signature, IHDR en tête).</summary>
    public static bool TryRead(ReadOnlySpan<byte> header, out int width, out int height)
    {
        width = height = 0;
        if (header.Length < 24 || !header[..8].SequenceEqual(Signature)) return false;
        if (!header.Slice(12, 4).SequenceEqual("IHDR"u8)) return false;

        uint w = BinaryPrimitives.ReadUInt32BigEndian(header.Slice(16, 4));
        uint h = BinaryPrimitives.ReadUInt32BigEndian(header.Slice(20, 4));
        if (w is 0 or > int.MaxValue || h is 0 or > int.MaxValue) return false;
        width = (int)w;
        height = (int)h;
        return true;
    }

    /// <summary>Lit les 24 premiers octets de <paramref name="path"/>.</summary>
    public static bool TryRead(string path, out int width, out int height)
    {
        Span<byte> buffer = stackalloc byte[24];
        using var stream = File.OpenRead(path);
        int read = stream.ReadAtLeast(buffer, buffer.Length, throwOnEndOfStream: false);
        return TryRead(buffer[..read], out width, out height);
    }
}
