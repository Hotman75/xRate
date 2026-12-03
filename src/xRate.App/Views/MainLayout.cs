using System;

namespace xRate.App.Views;

/// <summary>Heights decided by <see cref="MainLayout.Compute"/> for the main screen body.</summary>
/// <param name="FavoritesHeight">Height of the favorites section (header + list card).</param>
/// <param name="ChartFills">True: the chart row takes the remaining height (star); false: the chart keeps its own height and a filler takes the rest.</param>
/// <param name="ChartHeaderOnly">True: the chart card is reduced to its header (short window).</param>
internal readonly record struct MainLayoutResult(double FavoritesHeight, bool ChartFills, bool ChartHeaderOnly);

/// <summary>
/// Vertical layout of the main screen body (phase 3, mockup a-main.html): source card, favorites, chart.
/// The favorites take their natural height (one 48 px row per favorite) and always show at least 2 rows;
/// an expanded chart takes the rest, with a minimum height; below <see cref="ShortViewHeight"/> the chart keeps
/// its header only, as when the favorites minimum would leave it under <see cref="ExpandedChartMinHeight"/>.
/// Pure: the heights measured by the view come in, the decisions go out. Not unit-tested: it lives in the WinUI
/// app project, which no test project references (xRate.Presentation.Tests targets Presentation and Core only).
/// </summary>
internal static class MainLayout
{
    /// <summary>Section header (44 px, "Favorites" + Add currency).</summary>
    public const double SectionHeaderHeight = 44;

    /// <summary>One favorite row.</summary>
    public const double RowHeight = 48;

    /// <summary>List card chrome: padding 4 + 4, border 1 + 1.</summary>
    public const double ListCardChrome = 10;

    /// <summary>Natural height of the empty state card content (icon, title, help, paddings).</summary>
    public const double EmptyStateHeight = 140;

    /// <summary>Rows always visible in the scrolling list (when there are that many).</summary>
    public const int MinVisibleRows = 2;

    /// <summary>Minimum height of an expanded chart card, gap above included (header + a readable plot).</summary>
    /// <remarks>Phase 11: 200 → 252, the range selector has its own row under the header.</remarks>
    public const double ExpandedChartMinHeight = 252;

    /// <summary>
    /// Phase 11: minimum height of an expanded chart card in Compare mode, gap above included (header, ranges, a readable
    /// plot and one row of series chips).
    /// </summary>
    public const double CompareChartMinHeight = 330;

    /// <summary>
    /// Height of the main view (window minus the 40 px title bar) under which the chart shows its header only:
    /// a window under ~600 px.
    /// </summary>
    public const double ShortViewHeight = 560;

    /// <param name="viewHeight">Height of the whole main view (title bar excluded).</param>
    /// <param name="availableHeight">Height left for favorites + chart (body minus source card and paddings).</param>
    /// <param name="favoriteCount">Number of favorites.</param>
    /// <param name="chartVisible">Chart card shown (setting on and a selected currency).</param>
    /// <param name="chartExpanded">Chart expanded (remembered collapse state).</param>
    /// <param name="chartCompactHeight">Measured height of the chart card reduced to its header, gap above included.</param>
    /// <param name="chartCompare">Phase 11: chart in Compare mode (minimum <see cref="CompareChartMinHeight"/>).</param>
    public static MainLayoutResult Compute(
        double viewHeight,
        double availableHeight,
        int favoriteCount,
        bool chartVisible,
        bool chartExpanded,
        double chartCompactHeight,
        bool chartCompare = false)
    {
        double natural = NaturalFavoritesHeight(favoriteCount);
        double minimum = Math.Min(natural, SectionHeaderHeight + ListCardChrome + MinVisibleRows * RowHeight);

        // Header only in a short window, or when the favorites minimum would leave the expanded chart under
        // the expanded minimum (ExpandedChartMinHeight, CompareChartMinHeight in Compare mode): the plot is never squashed.
        double chartMinimum = chartCompare ? CompareChartMinHeight : ExpandedChartMinHeight;
        bool tooShort = viewHeight < ShortViewHeight || availableHeight < minimum + chartMinimum;
        bool headerOnly = chartVisible && chartExpanded && tooShort;
        bool chartFills = chartVisible && chartExpanded && !headerOnly;

        double chartReserve = !chartVisible ? 0 : chartFills ? chartMinimum : Math.Max(0, chartCompactHeight);
        double room = Math.Max(0, availableHeight - chartReserve);

        double height = Math.Max(minimum, Math.Min(natural, room));
        return new MainLayoutResult(height, chartFills, headerOnly);
    }

    /// <summary>Header + list card with every row (or the empty state).</summary>
    public static double NaturalFavoritesHeight(int favoriteCount) =>
        SectionHeaderHeight + ListCardChrome + (favoriteCount <= 0 ? EmptyStateHeight : favoriteCount * RowHeight);
}
