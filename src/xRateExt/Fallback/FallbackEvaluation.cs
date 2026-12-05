using xRate.Presentation.Palette;
using xRate.Presentation.Palette.Search;
using xRateExt.Search;

namespace xRateExt.Fallback;

/// <summary>Root search computed once by <see cref="FallbackQuerySession"/> and shown by each fallback item.</summary>
/// <param name="Result">Computed result (status, rows, rows by target index).</param>
/// <param name="Rates">Rates it was computed from (sync state of the subtitle).</param>
/// <param name="Context">Context of the computation (texts, culture).</param>
internal sealed record FallbackEvaluation(AdjustedResult Result, PaletteRateSet Rates, PaletteContext Context);
