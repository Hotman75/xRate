namespace xRate.Presentation.Windowing;

/// <summary>
/// Heights of the compact window (vertical list, at most 6 visible lines,
/// scrolling beyond, fixed width). Logical pixels; must stay aligned with CompactView.xaml
/// (bar 32, input line 44, lines 34, list margins 2 + 6) and CompactRow.xaml (height 34).
/// </summary>
public static class CompactLayout
{
    /// <summary>Fixed width of the window.</summary>
    public const int Width = 300;

    /// <summary>Top bar (drag area, pin, expand, close).</summary>
    public const int BarHeight = 32;

    /// <summary>Source amount input line.</summary>
    public const int InputHeight = 44;

    /// <summary>One currency line (also the place of the empty state or of the input error).</summary>
    public const int RowHeight = 34;

    /// <summary>Vertical margins of the list (2 at the top, 6 at the bottom).</summary>
    public const int ListPadding = 8;

    /// <summary>At most this many visible lines; the list scrolls beyond.</summary>
    public const int MaxVisibleRows = 6;

    /// <summary>Lines reserved by default before the list is known (former default value of Compact.RowCount).</summary>
    public const int DefaultVisibleRows = 3;

    /// <summary>Number of visible lines for <paramref name="rowCount"/> currencies: 1 to <see cref="MaxVisibleRows"/>.</summary>
    public static int VisibleRows(int rowCount) => Math.Clamp(rowCount, 1, MaxVisibleRows);

    /// <summary>Lines reserved for the input error message (2 lines of text and its margin, ~38 px).</summary>
    public const int ErrorRows = 2;

    /// <summary>
    /// Number of visible lines for <paramref name="rowCount"/> currencies; at least <see cref="ErrorRows"/> when the
    /// error message replaces the list (<paramref name="hasError"/>), so that it is not clipped with a single currency.
    /// </summary>
    public static int VisibleRows(int rowCount, bool hasError) =>
        hasError ? Math.Max(VisibleRows(rowCount), ErrorRows) : VisibleRows(rowCount);

    /// <summary>Logical height of the window for <paramref name="rowCount"/> currencies (limited to 1-6 visible lines).</summary>
    public static int HeightFor(int rowCount) => BarHeight + InputHeight + ListPadding + VisibleRows(rowCount) * RowHeight;

    /// <summary>
    /// Top ordinate of the window kept in the work area after growing: the top-left corner does not
    /// move, unless the bottom would exceed the area (the window then moves up, without going above the top).
    /// Pixels physiques.
    /// </summary>
    public static int KeepBottomInside(int top, int height, ScreenRect workArea)
    {
        if (workArea.IsEmpty) return top;
        if (top + height <= workArea.Bottom) return top;
        return Math.Max(workArea.Y, workArea.Bottom - height);
    }
}
