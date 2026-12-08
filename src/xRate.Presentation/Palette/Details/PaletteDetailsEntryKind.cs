namespace xRate.Presentation.Palette.Details;

/// <summary>Kind of a <see cref="PaletteDetailsEntry"/>. New members go at the end.</summary>
public enum PaletteDetailsEntryKind
{
    /// <summary>Key and text value ("Rate" · "1 EUR = 1.0834 USD").</summary>
    Text,

    /// <summary>Key and tags ("Last 7 days" · [Low 1.07] [High 1.09] [▲ 0.42%]).</summary>
    Tags,

    /// <summary>Separator, with an optional title.</summary>
    Separator
}
