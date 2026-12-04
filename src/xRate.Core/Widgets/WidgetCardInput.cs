using xRate.Core.Board;
using xRate.Core.Currencies;

namespace xRate.Core.Widgets;

/// <summary>What a widget card shows.</summary>
/// <param name="Size">Widget size (number of rows: 1 / 3 / 5).</param>
/// <param name="Source">Source currency.</param>
/// <param name="Amount">Source amount ("1 EUR equals"); row values = rate × amount.</param>
/// <param name="Quotes">Favorites (see <see cref="BoardBuilder"/>); only the first rows fitting the size are shown.</param>
/// <param name="SourceName">Rates provider ("Frankfurter"), or null when unknown.</param>
/// <param name="RatesDate">Publication date of the rates, or null when unknown.</param>
/// <param name="FetchedAtUtc">Last successful sync (UTC), or null when unknown.</param>
/// <param name="NowUtc">Current time (UTC).</param>
public sealed record WidgetCardInput(
    WidgetSize Size,
    CurrencyCode Source,
    double Amount,
    IReadOnlyList<FavoriteQuote> Quotes,
    string? SourceName,
    DateOnly? RatesDate,
    DateTime? FetchedAtUtc,
    DateTime NowUtc)
{
    /// <summary>Word after the source amount ("1 EUR equals").</summary>
    public string EqualsText { get; init; } = "equals";

    /// <summary>Message shown when there is no favorite.</summary>
    public string EmptyText { get; init; } = "Add favorites in xRate";

    /// <summary>Tooltip of the refresh button of the footer.</summary>
    public string RefreshText { get; init; } = "Refresh";

    /// <summary>Stroke color of the sparklines (brand blue of the reference design by default).</summary>
    public string SparklineColor { get; init; } = SparklineSvg.BrandColor;
}
