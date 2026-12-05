namespace xRate.Core.Widgets;

/// <summary>Data of a widget card, bound to the templates of <see cref="WidgetTemplates"/> (serialized in camelCase).</summary>
/// <param name="Size">"small", "medium" or "large".</param>
/// <param name="BaseCode">Source currency code ("EUR").</param>
/// <param name="BaseLabel">Source amount and code ("1 EUR").</param>
/// <param name="EqualsText">Word after the source amount ("equals").</param>
/// <param name="HasRows">False when there is no favorite: the card shows <paramref name="EmptyText"/>.</param>
/// <param name="EmptyText">Message without favorites.</param>
/// <param name="Rows">Rows shown (1 / 3 / 5 at most).</param>
/// <param name="Footer">"Frankfurter · Rates from 29/11 · synced 2 min ago".</param>
/// <param name="FooterShort">"Synced 2 min ago" (small size).</param>
public sealed record WidgetCardData(
    string Size,
    string BaseCode,
    string BaseLabel,
    string EqualsText,
    bool HasRows,
    string EmptyText,
    IReadOnlyList<WidgetRowData> Rows,
    string Footer,
    string FooterShort)
{
    /// <summary>Tooltip of the refresh button of the footer ("Refresh").</summary>
    public string RefreshText { get; init; } = "Refresh";

    /// <summary>Pair line of the small card: "1 EUR → USD", or "1 USD → EUR" when inverted; empty without rows.</summary>
    public string PairLabel { get; init; } = string.Empty;

    /// <summary>True when the small card shows its "Swap" button (a favorite is shown).</summary>
    public bool CanSwap { get; init; }

    /// <summary>True when the small card shows its "Next" button (more than one favorite).</summary>
    public bool HasNext { get; init; }

    /// <summary>State sent by the "Swap" button (<see cref="WidgetViewState.ToText"/>).</summary>
    public string SwapState { get; init; } = string.Empty;

    /// <summary>State sent by the "Next" button (<see cref="WidgetViewState.ToText"/>).</summary>
    public string NextState { get; init; } = string.Empty;

    /// <summary>Tooltip of the "Swap" button ("Swap").</summary>
    public string SwapText { get; init; } = "Swap";

    /// <summary>Tooltip of the "Next" button ("Next favorite").</summary>
    public string NextText { get; init; } = "Next favorite";
}
