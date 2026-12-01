using xRate.Core.Currencies;

namespace xRate.Presentation.Palette;

/// <summary>
/// Platform-free description of a palette row, built by the composers and mapped to a <c>ListItem</c> by the
/// extension. <paramref name="Icon"/>: currency whose flag is shown; <paramref name="Section"/>: list section
/// title; <paramref name="WithSyncInfo"/>: the extension appends the sync suffix and badges to the subtitle.
/// </summary>
public sealed record PaletteRow(
    PaletteRowKind Kind,
    string Title,
    string Subtitle,
    CurrencyCode? Icon,
    PaletteAction Primary,
    IReadOnlyList<PaletteAction> More,
    IReadOnlyList<string> Tags,
    string? Section = null,
    bool WithSyncInfo = false);
