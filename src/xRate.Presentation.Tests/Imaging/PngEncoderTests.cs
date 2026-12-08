using xRate.Presentation.Imaging;

namespace xRate.Presentation.Tests.Imaging;

public sealed class PngEncoderTests
{
    [Fact]
    public void Encode_ProducesValidChunksInOrder()
    {
        byte[] png = PngEncoder.Encode(Pattern(5, 3), 5, 3);

        var chunks = PngTestDecoder.ReadChunks(png);

        Assert.Equal(["IHDR", "IDAT", "IEND"], chunks.Select(c => c.Type));
        Assert.Empty(chunks[^1].Data);
    }

    [Fact]
    public void Encode_RoundTripsEveryByte()
    {
        byte[] rgba = Pattern(37, 23);

        var image = PngTestDecoder.Decode(PngEncoder.Encode(rgba, 37, 23));

        Assert.Equal(37, image.Width);
        Assert.Equal(23, image.Height);
        Assert.Equal(rgba, image.Rgba);
    }

    [Fact]
    public void Encode_SinglePixel_RoundTrips()
    {
        byte[] rgba = [10, 200, 30, 128];

        Assert.Equal(rgba, PngTestDecoder.Decode(PngEncoder.Encode(rgba, 1, 1)).Rgba);
    }

    [Fact]
    public void Encode_IsDeterministic()
    {
        byte[] rgba = Pattern(16, 16);

        Assert.Equal(PngEncoder.Encode(rgba, 16, 16), PngEncoder.Encode(rgba, 16, 16));
    }

    [Theory]
    [InlineData(0, 1)]
    [InlineData(1, 0)]
    [InlineData(-1, 1)]
    public void Encode_NonPositiveSize_Throws(int width, int height) =>
        Assert.Throws<ArgumentOutOfRangeException>(() => PngEncoder.Encode([], width, height));

    [Fact]
    public void Encode_WrongBufferLength_Throws() =>
        Assert.Throws<ArgumentException>(() => PngEncoder.Encode(new byte[15], 2, 2));

    [Theory]
    [InlineData(int.MaxValue / 2, 1)]       // stride overflows
    [InlineData(1 << 20, 1 << 10)]          // filtered buffer overflows
    public void FilterScanlines_OversizedImage_OverflowsInsteadOfWrapping(int width, int height) =>
        Assert.Throws<OverflowException>(() => PngEncoder.FilterScanlines([], width, height));

    [Fact]
    public void Crc32_MatchesKnownCheckValue() =>
        Assert.Equal(0xCBF43926u, Crc32.Compute("123456789"u8));

    [Theory]
    [InlineData(10, 20, 15, 15)]
    [InlineData(10, 20, 25, 10)]
    [InlineData(10, 10, 30, 10)]
    [InlineData(5, 50, 0, 50)]
    public void Paeth_FollowsSpecification(int a, int b, int c, int expected) =>
        Assert.Equal(expected, PngEncoder.Paeth(a, b, c));

    /// <summary>Gradients, noise-like values and wrap-arounds so that every filter type gets picked somewhere.</summary>
    private static byte[] Pattern(int width, int height)
    {
        var rgba = new byte[width * height * 4];
        for (int y = 0; y < height; y++)
            for (int x = 0; x < width; x++)
            {
                int i = (y * width + x) * 4;
                rgba[i] = (byte)(x * 7);
                rgba[i + 1] = (byte)(y * 11);
                rgba[i + 2] = (byte)((x * 31) ^ (y * 17));
                rgba[i + 3] = (byte)(255 - x - y);
            }
        return rgba;
    }
}
