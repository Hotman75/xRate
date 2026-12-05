namespace xRate.Core.Widgets;

/// <summary>Data of an action (<see cref="WidgetVerbs"/>), as written by the templates (all optional).</summary>
internal sealed class WidgetActionData
{
    /// <summary>Source currency code ("EUR").</summary>
    public string? Base { get; set; }

    /// <summary>Favorite code ("USD"); absent for a click on the card.</summary>
    public string? Quote { get; set; }

    /// <summary>Source + favorite codes ("EURUSD"), kept for compatibility with the first templates.</summary>
    public string? Pair { get; set; }

    /// <summary>Target state of a swap / next action (<see cref="WidgetViewState.ToText"/> format).</summary>
    public string? State { get; set; }
}
