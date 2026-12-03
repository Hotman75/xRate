using xRate.Core.Parsing;

namespace xRate.Core.History;

/// <summary>
/// Date window of a zoomed chart (phase 11 §3.3), pure logic: every window built here lasts at least
/// <see cref="MinDays"/> days and stays within [<see cref="QueryDateParser.MinDate"/>, today]. The zoom reloads the
/// window through the Custom range (<see cref="IHistoryRangeService"/>), never by scaling the drawn geometry.
/// </summary>
/// <param name="From">First date (inclusive).</param>
/// <param name="To">Last date (inclusive).</param>
public readonly record struct ZoomWindow(DateOnly From, DateOnly To)
{
    /// <summary>Shortest window, in days (floor of the zoom).</summary>
    public const int MinDays = 7;

    /// <summary>Scale factor of one zoom-in step (<c>+</c> key).</summary>
    public const double ZoomInFactor = 0.5;

    /// <summary>Scale factor of one zoom-out step (<c>-</c> key).</summary>
    public const double ZoomOutFactor = 2;

    /// <summary>Length of the window in days (<see cref="To"/> minus <see cref="From"/>).</summary>
    public int Days => To.DayNumber - From.DayNumber;

    /// <summary>Window of a fixed range ending today (Max starts at <see cref="QueryDateParser.MinDate"/>).</summary>
    public static ZoomWindow ForRange(HistoryRange range, DateOnly today) => Create(range.From(today), today, today);

    /// <summary>
    /// Window from two dates in any order (selection band): widened to <see cref="MinDays"/> around its center when
    /// shorter, then moved inside [MinDate, <paramref name="today"/>] keeping its length when possible.
    /// </summary>
    public static ZoomWindow Create(DateOnly a, DateOnly b, DateOnly today)
    {
        int lo = Math.Min(a.DayNumber, b.DayNumber);
        int hi = Math.Max(a.DayNumber, b.DayNumber);
        int days = Math.Max(hi - lo, MinDays);
        int start = lo - (days - (hi - lo)) / 2;
        return Place(start, days, today);
    }

    /// <summary>True when <paramref name="other"/> lies within this window (bounds included).</summary>
    public bool Contains(ZoomWindow other) => From <= other.From && To >= other.To;

    /// <summary>True when a zoom-in step can still shorten the window.</summary>
    public bool CanZoomIn => Days > MinDays;

    /// <summary>True when a zoom-out step can still widen the window.</summary>
    public bool CanZoomOut(DateOnly today) => From > QueryDateParser.MinDate || To < Clamp(today);

    /// <summary>Window halved around <paramref name="anchor"/> (point read), or around its center when null.</summary>
    public ZoomWindow ZoomIn(DateOnly? anchor, DateOnly today) => Scale(ZoomInFactor, anchor, today);

    /// <summary>Window doubled around <paramref name="anchor"/> (point read), or around its center when null.</summary>
    public ZoomWindow ZoomOut(DateOnly? anchor, DateOnly today) => Scale(ZoomOutFactor, anchor, today);

    /// <summary>
    /// Window scaled by <paramref name="factor"/> around <paramref name="anchor"/>: the anchor keeps its relative position
    /// (a point read stays under the pointer); an anchor outside the window is clamped to it. Floor and bounds applied.
    /// </summary>
    public ZoomWindow Scale(double factor, DateOnly? anchor, DateOnly today)
    {
        if (!double.IsFinite(factor) || factor <= 0) throw new ArgumentOutOfRangeException(nameof(factor), factor, "Must be a finite value > 0.");

        int from = Math.Min(From.DayNumber, To.DayNumber);
        int to = Math.Max(From.DayNumber, To.DayNumber);
        int span = to - from;
        int pivot = anchor is { } p ? Math.Clamp(p.DayNumber, from, to) : from + span / 2;
        double fraction = span == 0 ? 0.5 : (double)(pivot - from) / span;

        int days = Math.Max((int)Math.Round(span * factor, MidpointRounding.AwayFromZero), MinDays);
        int start = pivot - (int)Math.Round(days * fraction, MidpointRounding.AwayFromZero);
        return Place(start, days, today);
    }

    /// <summary>Window of <paramref name="days"/> starting at day number <paramref name="start"/>, moved inside the bounds.</summary>
    private static ZoomWindow Place(int start, int days, DateOnly today)
    {
        int min = QueryDateParser.MinDate.DayNumber;
        int max = Clamp(today).DayNumber;
        if (days >= max - min) return new ZoomWindow(QueryDateParser.MinDate, DateOnly.FromDayNumber(max));

        start = Math.Clamp(start, min, max - days);
        return new ZoomWindow(DateOnly.FromDayNumber(start), DateOnly.FromDayNumber(start + days));
    }

    /// <summary>Today, never before <see cref="QueryDateParser.MinDate"/> plus the floor (bad clock).</summary>
    private static DateOnly Clamp(DateOnly today)
    {
        var earliest = QueryDateParser.MinDate.AddDays(MinDays);
        return today < earliest ? earliest : today;
    }
}
