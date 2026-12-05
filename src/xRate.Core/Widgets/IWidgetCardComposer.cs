namespace xRate.Core.Widgets;

/// <summary>
/// Builds the data JSON of the Windows widget card from the preferences (source, favorites), the shared rates
/// cache (amount 1) and the 7-day sparklines.
/// </summary>
public interface IWidgetCardComposer
{
    /// <summary>
    /// Data JSON of a card of <paramref name="size"/>. When <paramref name="refreshIfStale"/> is true, the shared
    /// cache is refreshed first if it is stale. Never throws for missing data (empty or partial card).
    /// </summary>
    Task<string> ComposeJsonAsync(WidgetSize size, bool refreshIfStale, CancellationToken ct);

    /// <summary>
    /// Same, for a widget in <paramref name="state"/> (small card: favorite and direction chosen by its buttons).
    /// Default: the state is ignored (card of <see cref="WidgetViewState.Default"/>).
    /// </summary>
    Task<string> ComposeJsonAsync(WidgetSize size, WidgetViewState state, bool refreshIfStale, CancellationToken ct) =>
        ComposeJsonAsync(size, refreshIfStale, ct);
}
