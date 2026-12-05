namespace xRate.Presentation.Palette;

/// <summary>
/// Color intent of a <see cref="PaletteTag"/>; the extension maps it to the tag colors. Never the only carrier of the
/// meaning: the text of an <see cref="Up"/> / <see cref="Down"/> tag holds its arrow ("▲ 0.42% 7d"). New members go at the end.
/// </summary>
public enum PaletteTagTone
{
    /// <summary>Default host style (fee, custom rate, rate date, status words).</summary>
    Neutral,

    /// <summary>Rising change (green).</summary>
    Up,

    /// <summary>Falling change (red).</summary>
    Down,

    /// <summary>Needs attention: offline, stale or corrected input.</summary>
    Warning,

    /// <summary>Highlight in the accent color.</summary>
    Accent
}
