using System.Buffers.Binary;
using xRate.Core.Helpers;
using xRate.Presentation.Tests.Localization;

namespace xRate.Presentation.Tests.Packaging;

/// <summary>
/// Round icons of the Command Palette extension (rendered by tools/assets/Render-ExtIcons.ps1): every catalog code has
/// a round flag (Assets/Round/{flag}.png) or a token (Assets/Tokens/{code}.png), and nothing else is shipped there.
/// </summary>
[Trait("Packaging", "true")]
public class ExtensionIconAssetsTests
{
    private const int IconSize = 128;

    private static string RoundDir => Path.Combine(RepoPaths.ExtProject, "Assets", "Round");

    private static string TokensDir => Path.Combine(RepoPaths.ExtProject, "Assets", "Tokens");

    /// <summary>Codes that get an icon: the built-in list plus the codes of the flag table.</summary>
    private static IEnumerable<string> CatalogCodes() =>
        CurrencyMapper.SupportedCurrencies.Select(c => c.IsoCode).Concat(CurrencyMapper.FlaggedCodes).Distinct(StringComparer.OrdinalIgnoreCase);

    private static string? IconOf(string code)
    {
        if (CurrencyMapper.GetFlagCode(code) is { } flag)
        {
            string round = Path.Combine(RoundDir, flag + ".png");
            if (File.Exists(round)) return round;
        }
        string token = Path.Combine(TokensDir, code.ToLowerInvariant() + ".png");
        return File.Exists(token) ? token : null;
    }

    [Fact]
    public void EveryCatalogCode_HasARoundIconOrAToken()
    {
        var missing = CatalogCodes().Where(code => IconOf(code) is null).ToList();
        Assert.Empty(missing);
    }

    [Fact]
    public void FlaggedCodes_UseTheirRoundFlag()
    {
        var missing = CurrencyMapper.FlaggedCodes
            .Where(code => !File.Exists(Path.Combine(RoundDir, CurrencyMapper.GetFlagCode(code) + ".png")))
            .ToList();
        Assert.Empty(missing);
    }

    [Fact]
    public void OnlyCatalogIconsAreShipped()
    {
        var flags = CurrencyMapper.FlaggedCodes.Select(c => CurrencyMapper.GetFlagCode(c)!).ToHashSet(StringComparer.OrdinalIgnoreCase);
        var tokens = CurrencyMapper.SupportedCurrencies
            .Where(c => CurrencyMapper.GetFlagCode(c.IsoCode) is null)
            .Select(c => c.IsoCode)
            .ToHashSet(StringComparer.OrdinalIgnoreCase);

        var extraRound = Directory.EnumerateFiles(RoundDir).Where(f => !flags.Contains(Path.GetFileNameWithoutExtension(f))).Select(RepoPaths.Relative);
        var extraTokens = Directory.EnumerateFiles(TokensDir).Where(f => !tokens.Contains(Path.GetFileNameWithoutExtension(f))).Select(RepoPaths.Relative);
        Assert.Empty(extraRound.Concat(extraTokens));
    }

    [Fact]
    public void Icons_ArePngOfTheExpectedSize()
    {
        var wrong = Directory.EnumerateFiles(RoundDir).Concat(Directory.EnumerateFiles(TokensDir))
            .Where(f => PngSize(f) != (IconSize, IconSize))
            .Select(RepoPaths.Relative)
            .ToList();
        Assert.Empty(wrong);
    }

    [Fact]
    public void RectangularFlags_AreNoLongerShipped() =>
        Assert.False(Directory.Exists(Path.Combine(RepoPaths.ExtProject, "Assets", "Flags")), "the extension uses the round flags only");

    [Fact]
    public void ExtensionProject_PackagesTheAssetSubfolders() =>
        Assert.Contains("Include=\"Assets\\**\\*.png\"", File.ReadAllText(RepoPaths.ExtCsproj), StringComparison.Ordinal);

    /// <summary>Width and height from the IHDR chunk; (0, 0) when the file is not a PNG.</summary>
    private static (int Width, int Height) PngSize(string path)
    {
        ReadOnlySpan<byte> signature = [0x89, 0x50, 0x4E, 0x47, 0x0D, 0x0A, 0x1A, 0x0A];
        byte[] header = new byte[24];
        using (var stream = File.OpenRead(path))
        {
            if (stream.Read(header, 0, header.Length) != header.Length) return (0, 0);
        }
        if (!header.AsSpan(0, 8).SequenceEqual(signature)) return (0, 0);
        return (BinaryPrimitives.ReadInt32BigEndian(header.AsSpan(16, 4)), BinaryPrimitives.ReadInt32BigEndian(header.AsSpan(20, 4)));
    }
}
