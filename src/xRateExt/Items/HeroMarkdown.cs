using System;
using System.Diagnostics;
using Windows.UI.ViewManagement;
using xRate.Presentation.Palette.Details;

namespace xRateExt.Items;

/// <summary>
/// Hero chart of the Details pane as a Markdown image placed before or after the body. <c>Details.HeroImage</c> is drawn by the
/// palette as a 64 px icon; a body image with the <c>--x-cmdpal-fit=fit</c> hint takes the width of the pane instead.
/// Markdown has no theme variants: the variant of the current Windows app theme is picked when the pane is built
/// (a palette theme forced apart from Windows, or a theme change while the pane is open, keeps that variant until the
/// pane is rebuilt; accepted trade-off for a full-width chart).
/// </summary>
internal static class HeroMarkdown
{
    /// <summary>Hint of the palette's Markdown image provider: scale the image to the column width.</summary>
    private const string FitHint = "?--x-cmdpal-fit=fit";

    private static readonly Lazy<UISettings> Settings = new(() => new UISettings());

    /// <summary>
    /// <paramref name="body"/> followed by the hero image of the current theme, with <paramref name="altText"/> for
    /// assistive technologies; <paramref name="body"/> when the path is unusable.
    /// </summary>
    public static string Append(string? body, PairHeroImage hero, string altText)
    {
        if (ImageOf(hero, altText) is not { } image) return body ?? string.Empty;
        return string.IsNullOrEmpty(body) ? image : body + "\n\n" + image;
    }

    /// <summary>
    /// The hero image of the current theme followed by <paramref name="body"/> (the chart first, as in the redesigned
    /// pane); <paramref name="body"/> when the path is unusable.
    /// </summary>
    public static string Prepend(string? body, PairHeroImage hero, string altText)
    {
        if (ImageOf(hero, altText) is not { } image) return body ?? string.Empty;
        return string.IsNullOrEmpty(body) ? image : image + "\n\n" + body;
    }

    /// <summary>Markdown image of the hero of the current theme with the fit hint; null when the path is not an absolute file path.</summary>
    private static string? ImageOf(PairHeroImage hero, string altText)
    {
        string path = IsDarkTheme() ? hero.Dark : hero.Light;
        if (!Uri.TryCreate(path, UriKind.Absolute, out Uri? uri) || !uri.IsFile) return null;
        // AbsoluteUri leaves parentheses and angle brackets as is; they would end the Markdown link destination.
        string destination = uri.AbsoluteUri.Replace("(", "%28", StringComparison.Ordinal).Replace(")", "%29", StringComparison.Ordinal)
            .Replace("<", "%3C", StringComparison.Ordinal).Replace(">", "%3E", StringComparison.Ordinal);
        string alt = altText.Replace("[", string.Empty, StringComparison.Ordinal).Replace("]", string.Empty, StringComparison.Ordinal);
        return $"![{alt}]({destination}{FitHint})";
    }

    /// <summary>Windows app theme (the palette follows it by default): dark when the app background color is dark.</summary>
    private static bool IsDarkTheme()
    {
        try
        {
            var background = Settings.Value.GetColorValue(UIColorType.Background);
            return background.R + background.G + background.B < 3 * 128;
        }
#pragma warning disable CA1031 // The theme only picks a variant: default to dark (the palette's default look).
        catch (Exception ex)
#pragma warning restore CA1031
        {
            Debug.WriteLine($"HeroMarkdown: theme unavailable: {ex.Message}");
            return true;
        }
    }
}
