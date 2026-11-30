namespace xRate.Core.Widgets;

/// <summary>Verbs of the Action.Execute actions of the widget cards (received by the widget provider).</summary>
public static class WidgetVerbs
{
    /// <summary>Refresh button of the footer.</summary>
    public const string Refresh = "refresh";

    /// <summary>Click on the card or on a row: opens xRate (row data: <c>pair</c> = "EURUSD").</summary>
    public const string Open = "open";
}
