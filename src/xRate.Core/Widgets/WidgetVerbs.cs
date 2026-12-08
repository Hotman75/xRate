namespace xRate.Core.Widgets;

/// <summary>Verbs of the Action.Execute actions of the widget cards (received by the widget provider).</summary>
public static class WidgetVerbs
{
    /// <summary>Refresh button of the footer.</summary>
    public const string Refresh = "refresh";

    /// <summary>Click on the card or on a row: opens xRate (row data: <c>pair</c> = "EURUSD").</summary>
    public const string Open = "open";

    /// <summary>"Swap" button of the small card: other direction (data: <c>state</c> = target <see cref="WidgetViewState"/>).</summary>
    public const string Swap = "swap";

    /// <summary>"Next" button of the small card: next favorite (data: <c>state</c> = target <see cref="WidgetViewState"/>).</summary>
    public const string Next = "next";
}
