namespace xRate.Core.Widgets;

/// <summary>Kind of action received from a widget card (see <see cref="WidgetVerbs"/>).</summary>
public enum WidgetActionKind
{
    /// <summary>Unknown verb or unreadable data: nothing to do.</summary>
    None,

    /// <summary>Refresh button of the footer.</summary>
    Refresh,

    /// <summary>Click on the card or on a row: open xRate on a pair.</summary>
    Open,

    /// <summary>"Swap" button of the small card: same favorite, other direction.</summary>
    Swap,

    /// <summary>"Next" button of the small card: next favorite.</summary>
    Next
}
