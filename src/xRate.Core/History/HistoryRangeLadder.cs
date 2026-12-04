namespace xRate.Core.History;

/// <summary>
/// Preset ranges from the shortest to the longest (1W, 1M, 3M, 1Y, 5Y, Max): display order of the segments and
/// steps of the Ctrl+wheel zoom. <see cref="Next"/> and <see cref="Previous"/> never wrap around.
/// </summary>
public static class HistoryRangeLadder
{
    /// <summary>Ranges from the shortest to the longest.</summary>
    public static IReadOnlyList<HistoryRange> Steps { get; } =
    [
        HistoryRange.Week,
        HistoryRange.Month,
        HistoryRange.ThreeMonths,
        HistoryRange.Year,
        HistoryRange.FiveYears,
        HistoryRange.Max,
    ];

    /// <summary>Position of <paramref name="range"/> in <see cref="Steps"/>; -1 for an unknown value.</summary>
    public static int IndexOf(HistoryRange range)
    {
        for (int i = 0; i < Steps.Count; i++)
        {
            if (Steps[i] == range) return i;
        }
        return -1;
    }

    /// <summary>Next longer range; null at <see cref="HistoryRange.Max"/> or for an unknown value.</summary>
    public static HistoryRange? Next(HistoryRange range)
    {
        int index = IndexOf(range);
        return index >= 0 && index < Steps.Count - 1 ? Steps[index + 1] : null;
    }

    /// <summary>Next shorter range; null at <see cref="HistoryRange.Week"/> or for an unknown value.</summary>
    public static HistoryRange? Previous(HistoryRange range)
    {
        int index = IndexOf(range);
        return index > 0 ? Steps[index - 1] : null;
    }

    /// <summary>
    /// Preset range whose length (from <see cref="HistoryRangeExtensions.From"/> to <paramref name="today"/>) is the
    /// closest to <paramref name="days"/>, on a logarithmic scale (7 days is as far from 14 as 28 is from 14);
    /// a tie goes to the shorter range. At most 1 day: <see cref="HistoryRange.Week"/>.
    /// </summary>
    public static HistoryRange Nearest(int days, DateOnly today)
    {
        if (days <= 1) return Steps[0];

        HistoryRange best = Steps[0];
        double bestDistance = double.MaxValue;
        foreach (var step in Steps)
        {
            int length = Math.Max(1, today.DayNumber - step.From(today).DayNumber);
            double distance = Math.Abs(Math.Log((double)days / length));
            if (distance < bestDistance)
            {
                best = step;
                bestDistance = distance;
            }
        }
        return best;
    }

    /// <summary><see cref="Nearest(int, DateOnly)"/> for the window <paramref name="from"/> – <paramref name="to"/>.</summary>
    public static HistoryRange Nearest(DateOnly from, DateOnly to, DateOnly today) =>
        Nearest(Math.Abs(to.DayNumber - from.DayNumber), today);
}
