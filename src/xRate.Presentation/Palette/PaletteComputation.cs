using xRate.Core.Currencies;
using xRate.Core.Parsing;

namespace xRate.Presentation.Palette;

/// <summary>
/// Result of <see cref="PaletteCalculator.Compute"/>: status, total in <paramref name="Target"/>, one line per term,
/// and the code without rate when <paramref name="Status"/> is <see cref="QueryEvaluationStatus.MissingRate"/>.
/// </summary>
public sealed record PaletteComputation(
    QueryEvaluationStatus Status,
    double? Total,
    CurrencyCode? Target,
    IReadOnlyList<PaletteLine> Lines,
    string? MissingCode);
