namespace xRate.Core.Widgets;

/// <summary>Action received from a widget card.</summary>
/// <param name="Kind">What to do.</param>
/// <param name="Base">Source currency code (for <see cref="WidgetActionKind.Open"/>); null otherwise.</param>
/// <param name="Quote">Quote currency code (for <see cref="WidgetActionKind.Open"/>); null when none (card click).</param>
public readonly record struct WidgetAction(WidgetActionKind Kind, string? Base, string? Quote)
{
    /// <summary>
    /// State asked for by the card (<see cref="WidgetActionKind.Swap"/> / <see cref="WidgetActionKind.Next"/>, data
    /// <c>state</c>); null when absent or unreadable: the provider then applies the action to the stored state.
    /// </summary>
    public WidgetViewState? TargetState { get; init; }
}
