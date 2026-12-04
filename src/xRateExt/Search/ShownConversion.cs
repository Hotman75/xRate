using xRate.Presentation.Palette;
using xRate.Presentation.Palette.Search;

namespace xRateExt.Search;

/// <summary>
/// Conversion currently shown by the main page, kept to redraw it when the sync state or the favorites change
/// (v1 <c>FinalLayoutState</c>).
/// </summary>
internal sealed record ShownConversion(int Generation, PaletteIntent Intent, PaletteContext Context, PaletteRateSet Rates);
