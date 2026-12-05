using System;
using System.Collections.Concurrent;
using System.IO;
using xRate.Core.Currencies;
using xRate.Core.Helpers;

namespace xRate.App.Flags;

/// <summary>
/// Currency code → flag to draw: flag-icons SVG (Assets/Flags/svg/{flag}.svg) when present, otherwise the
/// historical PNG (Assets/Flags/{flag}.png), otherwise a round token drawn in XAML (metals, cryptos, XDR,
/// unknown codes). The flag name comes from <see cref="CurrencyMapper.GetFlagCode"/> (CurrencyFlagTable).
/// Results are cached per code (file existence is checked once). Thread-safe, no UI dependency.
/// </summary>
public static class FlagAssetResolver
{
    private const string FlagsFolder = "Assets/Flags/";

    private static readonly ConcurrentDictionary<string, FlagAsset> s_cache = new(StringComparer.OrdinalIgnoreCase);

    private static readonly ConcurrentDictionary<string, byte> s_failedSvg = new(StringComparer.OrdinalIgnoreCase);

    private static readonly FlagAsset s_empty = new(FlagAssetKind.Token, null, FlagTokenKind.Neutral, string.Empty);

    /// <summary>Flag of <paramref name="currencyCode"/> (case-insensitive); a neutral token without label for null or blank.</summary>
    public static FlagAsset Resolve(string? currencyCode)
    {
        string code = (currencyCode ?? string.Empty).Trim();
        return code.Length == 0 ? s_empty : s_cache.GetOrAdd(code.ToUpperInvariant(), Create);
    }

    /// <summary>
    /// Records that the SVG file <paramref name="svgUri"/> could not be rendered: later calls to
    /// <see cref="Resolve"/> fall back to the PNG (or the token) for every code using it.
    /// </summary>
    public static void MarkSvgFailed(Uri svgUri)
    {
        ArgumentNullException.ThrowIfNull(svgUri);
        s_failedSvg[svgUri.OriginalString] = 0;
        s_cache.Clear();
    }

    private static FlagAsset Create(string code)
    {
        string? flag = CurrencyMapper.GetFlagCode(code);
        if (flag is not null)
        {
            string svg = "svg/" + flag + ".svg";
            string svgUri = "ms-appx:///" + FlagsFolder + svg;
            if (!s_failedSvg.ContainsKey(svgUri) && AssetExists(svg))
                return new FlagAsset(FlagAssetKind.Svg, new Uri(svgUri), FlagTokenKind.Neutral, string.Empty);

            string png = flag + ".png";
            if (AssetExists(png))
                return new FlagAsset(FlagAssetKind.Png, new Uri("ms-appx:///" + FlagsFolder + png), FlagTokenKind.Neutral, string.Empty);
        }
        return CreateToken(code);
    }

    // Kind and label from the shared table (the extension icons are rendered from it too).
    private static FlagAsset CreateToken(string code) =>
        new(FlagAssetKind.Token, null, FlagTokenKindMap.FromShared(FlagTokenTable.GetKind(code)), FlagTokenTable.GetLabel(code));

    private static bool AssetExists(string relativePath) =>
        File.Exists(Path.Combine(AppContext.BaseDirectory, FlagsFolder + relativePath));
}
