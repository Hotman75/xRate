namespace xRate.Presentation.Board;

/// <summary>
/// Context of the rates used by the board (phase 7b, <c>RateContextBar</c>): fee and past date.
/// <see cref="None"/> (current rates, no fee) by default: the bar is hidden.
/// </summary>
/// <param name="FeePercent">Fee applied to the amounts ("Fee 2.5%"); null = none.</param>
/// <param name="AsOf">Date asked for ("Rates of Mar 1, 2024"); null = current rates.</param>
/// <param name="EffectiveDate">Date of the rates actually used when different from <paramref name="AsOf"/> ("rate of Feb 29, 2024"); null otherwise.</param>
/// <param name="IsLoadingDated">True while the rates of <paramref name="AsOf"/> are loading (no amount is shown with the current rates meanwhile).</param>
/// <param name="DatedError">"No rate for BTC on Mar 1, 2024"; null when none.</param>
public sealed record BoardRateContext(
    double? FeePercent,
    DateOnly? AsOf,
    DateOnly? EffectiveDate,
    bool IsLoadingDated,
    string? DatedError)
{
    /// <summary>Current rates, no fee.</summary>
    public static BoardRateContext None { get; } = new(null, null, null, false, null);

    /// <summary>True when the context bar has something to show.</summary>
    public bool IsVisible => FeePercent is not null || AsOf is not null;
}
