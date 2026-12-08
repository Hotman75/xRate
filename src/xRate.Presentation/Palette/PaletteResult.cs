namespace xRate.Presentation.Palette;

/// <summary>
/// Result of <see cref="PaletteResultComposer.Compose"/>: <paramref name="Computation"/> of the first target (status
/// of the whole result, as before), every row in display order, and <paramref name="TargetRows"/>: the main row of each
/// target that converted, in target order (root results of the 2nd and 3rd targets).
/// </summary>
public sealed record PaletteResult(PaletteComputation Computation, IReadOnlyList<PaletteRow> Rows, IReadOnlyList<PaletteRow> TargetRows)
{
    /// <summary>
    /// Main row of each target by target index (null for a target that did not convert, e.g. a missing rate), even when
    /// the whole result failed: the 2nd target keeps its slot when the 1st fails. Empty when the query did not get that far.
    /// </summary>
    public IReadOnlyList<PaletteRow?> TargetSlots { get; init; } = [];
}
