using System;

namespace xRate.App.Views;

/// <summary>Heights decided by <see cref="MainLayout.Compute"/> for the main screen body.</summary>
/// <param name="FavoritesHeight">Height of the favorites section (header + list card + notice line).</param>
/// <param name="ChartFills">True: the chart row takes the remaining height (star); false: the chart keeps its own height and a filler takes the rest.</param>
/// <param name="ChartHeight">Fixed height of the expanded chart row (gap above included) when the body overflows; 0 otherwise.</param>
/// <param name="Overflow">Height missing for the whole list and the expanded chart minimum: the body scrolls by that much (0 when it fits).</param>
internal readonly record struct MainLayoutResult(double FavoritesHeight, bool ChartFills, double ChartHeight = 0, double Overflow = 0);

/// <summary>
/// Vertical layout of the main screen body: source card, favorites, chart.
/// The favorites take their natural height (one 48 px row per displayed currency: temporaries + favorites) and always
/// show at least 2 rows; an expanded chart takes the rest, with a minimum height. The chart is never hidden: when the
/// whole list and the expanded minimum don't fit, both keep those heights and the body scrolls (<see cref="MainLayoutResult.Overflow"/>).
/// With the chart collapsed or hidden, the list scrolls inside its card as before.
/// The window height itself follows the content (<see cref="xRate.Presentation.Windowing.ContentFitCalculator"/>,
/// with the preferred heights below).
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
    /// <remarks>
    /// 200 → 252, the range selector has its own row under the header; 252 → 330, the Low / High / Avg legend and the
    /// 7d / 30d pills under the plot left it only ~25 px at 252.
    /// </remarks>
    public const double ExpandedChartMinHeight = 330;

    /// <summary>
    /// Preferred height of an expanded chart card, gap above included, when the window is fitted
    /// to its content (about the chart of the default 744 px window with 3 favorites).
    /// </summary>
    public const double ExpandedChartPreferredHeight = 340;

    /// <summary>
    /// Minimum height of an expanded chart card in Compare mode, gap above included (header, ranges, a readable
    /// plot, two rows of chips (32 more than one row) and the limit hint (~10): lot C3).
    /// </summary>
    public const double CompareChartMinHeight = 372;

    /// <summary>Preferred height of an expanded chart card in Compare mode, gap above included.</summary>
    public const double CompareChartPreferredHeight = 400;

    /// <summary>
    /// Minimum view height (window minus the 40 px title bar) used when the window is fitted with an expanded chart:
    /// a window of ~600 px at least.
    /// </summary>
    public const double ShortViewHeight = 560;

    /// <summary>Custom title bar of the main window (MainWindow.xaml, first row).</summary>
    public const double TitleBarHeight = 40;

    /// <summary>
    /// Startup estimate of the view height taken by everything but the list and the chart, before
    /// the first layout: body padding 4 + source card 114 (padding 14, header 32, amount 64, underline 2, border 2) +
    /// footer 48. Rating prompt and context bar closed. The first measured fit corrects it.
    /// </summary>
    public const double EstimatedFixedHeight = 166;

    /// <summary>Logical pixels of tolerance in the overflow test (DPI rounding of a fitted window).</summary>
    private const double RoundingTolerance = 0.5;

    /// <param name="availableHeight">Height left for favorites + chart (body minus source card and paddings).</param>
    /// <param name="rowCount">Number of displayed rows (temporaries + favorites).</param>
    /// <param name="chartVisible">Chart card shown (setting on and a selected currency).</param>
    /// <param name="chartExpanded">Chart expanded (remembered collapse state).</param>
    /// <param name="chartCompactHeight">Measured height of the chart card reduced to its header, gap above included.</param>
    /// <param name="chartCompare">chart in Compare mode (minimum <see cref="CompareChartMinHeight"/>).</param>
    /// <param name="noticeHeight">Height of the notice line under the list (limit message), margin included; 0 when hidden.</param>
    public static MainLayoutResult Compute(
        double availableHeight,
        int rowCount,
        bool chartVisible,
        bool chartExpanded,
        double chartCompactHeight,
        bool chartCompare = false,
        double noticeHeight = 0)
    {
        double natural = NaturalFavoritesHeight(rowCount, noticeHeight);
        double minimum = Math.Min(natural, SectionHeaderHeight + ListCardChrome + MinVisibleRows * RowHeight + Math.Max(0, noticeHeight));

        // The whole list would leave the expanded chart under its minimum (ExpandedChartMinHeight,
        // CompareChartMinHeight in Compare mode): the plot is never squashed nor hidden, the body scrolls instead.
        // The chart header (pair, unit rate, toggles) stays fully visible without scrolling: the list gives up rows for
        // it (down to its minimum, it then scrolls inside); only the plot under the header may need the body scroll.
        double chartMinimum = ChartMinimumHeight(chartCompare);
        bool expanded = chartVisible && chartExpanded;
        // Half a pixel of tolerance: a window fitted to these heights (physical pixels, rounded) must not tip over.
        if (expanded && availableHeight + RoundingTolerance < natural + chartMinimum)
        {
            double favorites = Math.Max(minimum, Math.Min(natural, Math.Floor(availableHeight - Math.Max(0, chartCompactHeight))));
            return new MainLayoutResult(favorites, ChartFills: false, ChartHeight: chartMinimum,
                Overflow: Math.Max(0, Math.Ceiling(favorites + chartMinimum - availableHeight)));
        }
        bool chartFills = expanded;

        double chartReserve = !chartVisible ? 0 : chartFills ? chartMinimum : Math.Max(0, chartCompactHeight);
        double room = Math.Max(0, availableHeight - chartReserve);

        double height = Math.Max(minimum, Math.Min(natural, room));
        return new MainLayoutResult(height, chartFills);
    }

    /// <summary>Header + list card with every row (or the empty state), plus the notice line when shown.</summary>
    public static double NaturalFavoritesHeight(int rowCount, double noticeHeight = 0) =>
        SectionHeaderHeight + ListCardChrome + (rowCount <= 0 ? EmptyStateHeight : rowCount * RowHeight)
        + Math.Max(0, noticeHeight);

    /// <summary>Gap kept between the settings flyout and the title bar above it.</summary>
    public const double SettingsFlyoutTopMargin = 8;

    /// <summary>Gap between the settings flyout and the Settings button under it (the flyout's own offset).</summary>
    public const double SettingsFlyoutAnchorGap = 4;

    /// <summary>Settings flyout outline (1 px top and bottom border of the presenter).</summary>
    public const double SettingsFlyoutChrome = 2;

    /// <summary>
    /// Client height (title bar included) of the window showing one currency with the chart collapsed: the settings
    /// flyout never gets less room than in that window.
    /// </summary>
    /// <param name="fixedHeight">View height taken by everything but the list and the chart (title bar excluded).</param>
    /// <param name="chartCompactHeight">Chart card reduced to its header, gap above included.</param>
    public static double SettingsMinimumClientHeight(double fixedHeight, double chartCompactHeight) =>
        TitleBarHeight + Math.Max(0, fixedHeight) + NaturalFavoritesHeight(1) + Math.Max(0, chartCompactHeight);

    /// <summary>
    /// Height of the settings panel between the title bar and the Settings button whose top edge is at
    /// <paramref name="anchorTop"/> (logical pixels from the top of the window client area).
    /// </summary>
    public static double SettingsPanelMaxHeight(double anchorTop) =>
        Math.Max(0, anchorTop - SettingsFlyoutAnchorGap - TitleBarHeight - SettingsFlyoutTopMargin - SettingsFlyoutChrome);

    /// <summary>Minimum height of an expanded chart card (gap above included).</summary>
    public static double ChartMinimumHeight(bool compare) => compare ? CompareChartMinHeight : ExpandedChartMinHeight;

    /// <summary>Preferred height of an expanded chart card (gap above included).</summary>
    public static double ChartPreferredHeight(bool compare) => compare ? CompareChartPreferredHeight : ExpandedChartPreferredHeight;
}
