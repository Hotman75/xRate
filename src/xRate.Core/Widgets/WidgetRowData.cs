namespace xRate.Core.Widgets;

/// <summary>One favorite row of a widget card.</summary>
/// <param name="Code">Favorite code ("USD").</param>
/// <param name="Name">Favorite name ("US dollar").</param>
/// <param name="Pair">Source + favorite codes ("EURUSD"), sent with the "open" action.</param>
/// <param name="Value">Converted amount in the culture's format ("1,0969"), "—" when the rate is unknown.</param>
/// <param name="Change">7-day change without sign ("0,4 %"), empty when unknown.</param>
/// <param name="Trend">"up", "down", "flat", or empty when unknown.</param>
/// <param name="ChangeText">Arrow and change ("▲ 0,4 %"), empty when unknown.</param>
/// <param name="Color">Adaptive Card color of the change: "Good", "Attention" or "Default".</param>
/// <param name="Spark">7-day sparkline as an SVG data-URI, empty when unavailable.</param>
/// <param name="SparkAlt">Alternative text of the sparkline.</param>
public sealed record WidgetRowData(
    string Code,
    string Name,
    string Pair,
    string Value,
    string Change,
    string Trend,
    string ChangeText,
    string Color,
    string Spark,
    string SparkAlt);
