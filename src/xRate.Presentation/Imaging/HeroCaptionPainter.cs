using xRate.Core.Charting;
using xRate.Presentation.Imaging.Text;

namespace xRate.Presentation.Imaging;

/// <summary>
/// Caption of a hero card (<see cref="HeroCaption"/>), laid out like the Details pane mockup: small label top left, big
/// value under it, change badge (rounded pill) right-aligned on the value line. Text comes from an
/// <see cref="ITextRasterizer"/> as coverage masks placed on whole pixels, so it stays crisp. Design units are scaled
/// like the rest of the card.
/// </summary>
internal static class HeroCaptionPainter
{
    internal const double Left = 16;
    internal const double Right = 16;
    internal const double LabelSize = 12;
    internal const double LabelBaseline = 27;
    internal const double ValueSize = 30;
    internal const double ValueBaseline = 61;
    internal const double BadgeHeight = 22;
    internal const double BadgeTextSize = 12;
    internal const double BadgePaddingX = 9;
    internal const double BadgeGap = 8;

    /// <summary>Rasterized texts of a caption.</summary>
    internal sealed record Masks(TextMask? Label, TextMask Value, TextMask? Badge, TrendDirection BadgeDirection);

    /// <summary>
    /// Masks of <paramref name="caption"/> at <paramref name="scale"/>; null when the value (or a non-empty label) cannot
    /// be drawn, so the caller falls back to a hero without text. A badge that cannot be drawn is simply left out.
    /// </summary>
    public static Masks? Rasterize(HeroCaption caption, ITextRasterizer text, double scale)
    {
        ArgumentNullException.ThrowIfNull(caption);
        ArgumentNullException.ThrowIfNull(text);
        if (string.IsNullOrWhiteSpace(caption.Value)) return null;

        TextMask? value = text.Rasterize(caption.Value, ValueSize * scale, TextWeight.Semibold);
        if (value is null) return null;

        TextMask? label = null;
        if (!string.IsNullOrWhiteSpace(caption.Label))
        {
            label = text.Rasterize(caption.Label, LabelSize * scale, TextWeight.Semibold);
            if (label is null) return null;
        }

        TextMask? badge = string.IsNullOrWhiteSpace(caption.Badge)
            ? null
            : text.Rasterize(caption.Badge, BadgeTextSize * scale, TextWeight.Semibold);
        return new Masks(label, value, badge, caption.BadgeDirection);
    }

    /// <summary>Draws <paramref name="masks"/> on <paramref name="raster"/>; returns where each part landed.</summary>
    public static HeroTextLayout Paint(SparklineRaster raster, HeroPalette palette, double scale, Masks masks)
    {
        int left = Px(Left * scale);
        PixelRect label = masks.Label is { } l ? Draw(raster, l, left, Px(LabelBaseline * scale), palette.Label) : default;
        PixelRect value = Draw(raster, masks.Value, left, Px(ValueBaseline * scale), palette.Value);

        PixelRect? pill = null, badgeText = null;
        if (masks.Badge is { } badge && badge.InkBounds() is { } ink)
        {
            int height = Px(BadgeHeight * scale);
            int padding = Px(BadgePaddingX * scale);
            int width = ink.Right - ink.Left + 2 * padding;
            int x = Px(raster.Width - Right * scale) - width;
            // Pill centered on the middle of the value's digits (about 0.35 em above the baseline).
            int centerY = Px((ValueBaseline - ValueSize * 0.35) * scale);
            int y = centerY - height / 2;
            int valueRight = left + masks.Value.Advance;
            if (x >= valueRight + Px(BadgeGap * scale))
            {
                var (fill, ink2) = palette.BadgeFor(masks.BadgeDirection);
                raster.FillRoundedRect(x, y, width, height, height / 2.0, fill);
                // Ink centered in the pill, both ways.
                int penX = x + padding - ink.Left;
                int baseline = y + (height - (ink.Bottom - ink.Top)) / 2 - ink.Top;
                badgeText = Draw(raster, badge, penX, baseline, ink2);
                pill = new PixelRect(x, y, width, height);
            }
        }

        return new HeroTextLayout(label, value, pill, badgeText);
    }

    /// <summary>Draws <paramref name="mask"/> with its pen origin at (<paramref name="penX"/>, <paramref name="baseline"/>).</summary>
    private static PixelRect Draw(SparklineRaster raster, TextMask mask, int penX, int baseline, RgbaColor color)
    {
        int x = penX - mask.OriginX, y = baseline - mask.Baseline;
        raster.FillMask(mask, x, y, color);
        return new PixelRect(x, y, mask.Width, mask.Height);
    }

    private static int Px(double value) => (int)Math.Round(value, MidpointRounding.AwayFromZero);
}
