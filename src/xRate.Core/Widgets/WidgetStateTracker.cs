namespace xRate.Core.Widgets;

/// <summary>
/// Latest <see cref="WidgetViewState"/> of each pinned widget, as decided by the widget provider ("Swap" / "Next" of the
/// small card). Each action applies to this current state, never to the state frozen in the button of a card that may
/// already be outdated: two quick taps on "Next" move two favorites, two taps on "Swap" come back. Thread-safe.
/// </summary>
/// <remarks>
/// The first action on a widget starts from the state the host kept (<c>CustomState</c>, read by the caller). "Next"
/// only increments the index: the favorites count is not known here and the card composition wraps it
/// (<see cref="WidgetViewState.EffectiveIndex"/>).
/// </remarks>
public sealed class WidgetStateTracker
{
    private readonly Dictionary<string, WidgetViewState> _states = new(StringComparer.Ordinal);
    private readonly Lock _gate = new();

    /// <summary>
    /// Applies <paramref name="kind"/> (<see cref="WidgetActionKind.Swap"/> or <see cref="WidgetActionKind.Next"/>) to
    /// the current state of <paramref name="widgetId"/> (<paramref name="initialState"/> when none is known yet) and
    /// keeps the result, returned. Any other kind keeps the current state.
    /// </summary>
    public WidgetViewState Apply(string widgetId, WidgetActionKind kind, Func<WidgetViewState> initialState)
    {
        ArgumentNullException.ThrowIfNull(widgetId);
        ArgumentNullException.ThrowIfNull(initialState);

        lock (_gate)
        {
            WidgetViewState current = _states.TryGetValue(widgetId, out var known) ? known : initialState();
            WidgetViewState next = kind switch
            {
                WidgetActionKind.Swap => current.Swapped(),
                WidgetActionKind.Next => current.Next(favoriteCount: 0),
                _ => current,
            };
            _states[widgetId] = next;
            return next;
        }
    }

    /// <summary>Latest state of <paramref name="widgetId"/>; null when no action was applied to it.</summary>
    public WidgetViewState? Latest(string widgetId)
    {
        ArgumentNullException.ThrowIfNull(widgetId);
        lock (_gate)
        {
            return _states.TryGetValue(widgetId, out var state) ? state : null;
        }
    }

    /// <summary>Forgets <paramref name="widgetId"/> (widget deleted).</summary>
    public void Forget(string widgetId)
    {
        ArgumentNullException.ThrowIfNull(widgetId);
        lock (_gate)
        {
            _states.Remove(widgetId);
        }
    }
}
