using CommunityToolkit.Mvvm.ComponentModel;
using xRate.Presentation.Board;

namespace xRate.Presentation.ViewModels;

/// <summary>
/// Phase 7b: rate context of the board (fee, past date) for the rate context bar, multi-currency breakdown under the
/// amount, and the past date chosen from "Convert at a past date…".
/// </summary>
public sealed partial class SourceCardViewModel
{
    /// <summary>Rate context of the board (BoardState.Context): fee pill, "Rates of …" pill, dated loading and error.</summary>
    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(AsOf))]
    public partial BoardRateContext RateContext { get; private set; } = BoardRateContext.None;

    /// <summary>Multi-currency query of the board (BoardState.Query, « 100 USD + 50 GBP »); null otherwise.</summary>
    [ObservableProperty]
    public partial BoardQuerySummary? Query { get; private set; }

    /// <summary>Date asked for (null: current rates).</summary>
    public DateOnly? AsOf => RateContext.AsOf;

    /// <summary>Converts at the rates of <paramref name="date"/> (null: back to the current rates). Never persisted.</summary>
    public void SetAsOf(DateOnly? date) => _board.SetAsOf(date);

    /// <summary>Projects the phase 7b part of <paramref name="state"/> (called by <see cref="Apply"/>).</summary>
    private void ApplyRateContext(BoardState state)
    {
        if (!Equals(RateContext, state.Context)) RateContext = state.Context;
        if (!Equals(Query, state.Query)) Query = state.Query;
    }
}
