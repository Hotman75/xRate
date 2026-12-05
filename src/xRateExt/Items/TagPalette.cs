using Microsoft.CommandPalette.Extensions;
using Microsoft.CommandPalette.Extensions.Toolkit;
using xRate.Presentation.Palette;

namespace xRateExt.Items;

/// <summary>
/// Maps a <see cref="PaletteTag"/> to a Command Palette <see cref="Tag"/>: Up on green (#0F7B0F), Down on red (#C42B1C),
/// both with white text (contrast above 4.5:1); the other tones keep the host style. The text always carries the arrow,
/// so the color is never the only signal.
/// </summary>
internal static class TagPalette
{
    private static readonly OptionalColor White = ColorHelpers.FromRgb(0xFF, 0xFF, 0xFF);
    private static readonly OptionalColor UpBackground = ColorHelpers.FromRgb(0x0F, 0x7B, 0x0F);
    private static readonly OptionalColor DownBackground = ColorHelpers.FromRgb(0xC4, 0x2B, 0x1C);

    /// <summary>Tag of <paramref name="tag"/>, colored by its tone.</summary>
    public static Tag ToTag(PaletteTag tag)
    {
        var result = new Tag(tag.Text);
        if (!string.IsNullOrEmpty(tag.ToolTip)) result.ToolTip = tag.ToolTip;

        switch (tag.Tone)
        {
            case PaletteTagTone.Up:
                result.Background = UpBackground;
                result.Foreground = White;
                break;
            case PaletteTagTone.Down:
                result.Background = DownBackground;
                result.Foreground = White;
                break;
        }
        return result;
    }
}
