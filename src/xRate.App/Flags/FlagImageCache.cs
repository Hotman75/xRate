using System;
using System.Collections.Generic;
using Microsoft.UI.Xaml.Media;
using Microsoft.UI.Xaml.Media.Imaging;

namespace xRate.App.Flags;

/// <summary>
/// Shared image sources for flags, per file and physical pixel size: one <see cref="SvgImageSource"/>
/// rasterized at the displayed size (or one <see cref="BitmapImage"/> decoded at that size for PNG files),
/// reused by every element showing the same flag. UI thread only.
/// When an SVG fails to render, the file is marked in <see cref="FlagAssetResolver"/> (PNG fallback)
/// and <see cref="SourceFailed"/> is raised so visible flags can refresh.
/// </summary>
public static class FlagImageCache
{
    /// <summary>Upper bound of cached sources (about 150 flags × a few sizes and scales); cleared when exceeded.</summary>
    private const int MaxEntries = 640;

    private static readonly Dictionary<(string Uri, int Pixels), ImageSource> s_sources = [];

    /// <summary>Raised (UI thread) with the URI of an SVG file that could not be rendered.</summary>
    public static event EventHandler<Uri>? SourceFailed;

    /// <summary>Image source of <paramref name="asset"/> at <paramref name="pixelSize"/> physical pixels; null for a token.</summary>
    /// <param name="asset">Resolved flag.</param>
    /// <param name="pixelSize">Side of the square, in physical pixels (diameter × rasterization scale).</param>
    public static ImageSource? Get(FlagAsset asset, int pixelSize)
    {
        ArgumentNullException.ThrowIfNull(asset);
        if (asset.Kind == FlagAssetKind.Token || asset.Uri is null) return null;
        int px = Math.Max(1, pixelSize);
        var key = (asset.Uri.OriginalString, px);
        if (s_sources.TryGetValue(key, out var cached)) return cached;

        if (s_sources.Count >= MaxEntries) s_sources.Clear();

        ImageSource source = asset.Kind == FlagAssetKind.Svg
            ? CreateSvg(asset.Uri, px)
            : new BitmapImage { DecodePixelHeight = px, DecodePixelType = DecodePixelType.Physical, UriSource = asset.Uri };
        s_sources[key] = source;
        return source;
    }

    private static SvgImageSource CreateSvg(Uri uri, int px)
    {
        var svg = new SvgImageSource { RasterizePixelWidth = px, RasterizePixelHeight = px };
        svg.OpenFailed += (_, _) =>
        {
            RemoveAll(uri.OriginalString);
            FlagAssetResolver.MarkSvgFailed(uri);
            SourceFailed?.Invoke(null, uri);
        };
        svg.UriSource = uri;
        return svg;
    }

    private static void RemoveAll(string uri)
    {
        var stale = new List<(string, int)>();
        foreach (var key in s_sources.Keys)
            if (key.Uri == uri) stale.Add(key);
        foreach (var key in stale) s_sources.Remove(key);
    }
}
