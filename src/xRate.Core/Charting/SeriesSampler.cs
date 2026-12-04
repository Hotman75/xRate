using xRate.Core.History;

namespace xRate.Core.Charting;

/// <summary>Reduces long series (1Y / 5Y) before drawing, keeping their visual shape.</summary>
public static class SeriesSampler
{
    /// <summary>
    /// Largest-Triangle-Three-Buckets downsampling (X = date) that always keeps the first and last points and,
    /// when <paramref name="maxPoints"/> ≥ 4, the global minimum and maximum.
    /// </summary>
    /// <param name="points">Series; invalid rates are dropped and dates sorted like <see cref="ChartGeometry.Build"/>.</param>
    /// <param name="maxPoints">Maximum number of points returned (≥ 2).</param>
    /// <returns>At most <paramref name="maxPoints"/> points sorted by date; the cleaned series when it is already short enough.</returns>
    public static IReadOnlyList<RatePoint> Downsample(IReadOnlyList<RatePoint> points, int maxPoints)
    {
        ArgumentNullException.ThrowIfNull(points);
        ArgumentOutOfRangeException.ThrowIfLessThan(maxPoints, 2);

        var data = SeriesSanitizer.CleanPoints(points);
        if (data.Count <= maxPoints) return data;

        int minIndex = 0, maxIndex = 0;
        for (int i = 1; i < data.Count; i++)
        {
            if (data[i].Rate < data[minIndex].Rate) minIndex = i;
            if (data[i].Rate > data[maxIndex].Rate) maxIndex = i;
        }

        var selected = Lttb(data, maxPoints);
        if (maxPoints >= 4)
        {
            if (!selected.Contains(minIndex) || !selected.Contains(maxIndex))
            {
                // Make room for both extremes, then force them in.
                selected = Lttb(data, maxPoints - 2);
                selected.Add(minIndex);
                selected.Add(maxIndex);
            }
        }
        return [.. selected.Order().Select(i => data[i])];
    }

    /// <summary>Indices selected by LTTB (first, one per bucket, last).</summary>
    private static HashSet<int> Lttb(List<RatePoint> data, int threshold)
    {
        int n = data.Count;
        var selected = new HashSet<int> { 0, n - 1 };
        if (threshold <= 2) return selected;

        double every = (double)(n - 2) / (threshold - 2);
        int a = 0;
        for (int i = 0; i < threshold - 2; i++)
        {
            int avgStart = (int)Math.Floor((i + 1) * every) + 1;
            int avgEnd = Math.Min((int)Math.Floor((i + 2) * every) + 1, n);
            double avgX = 0, avgY = 0;
            for (int j = avgStart; j < avgEnd; j++)
            {
                avgX += data[j].Date.DayNumber;
                avgY += data[j].Rate;
            }
            int avgCount = avgEnd - avgStart;
            avgX /= avgCount;
            avgY /= avgCount;

            int rangeStart = (int)Math.Floor(i * every) + 1;
            int rangeEnd = (int)Math.Floor((i + 1) * every) + 1;
            double ax = data[a].Date.DayNumber, ay = data[a].Rate;
            double maxArea = -1;
            int next = rangeStart;
            for (int j = rangeStart; j < rangeEnd; j++)
            {
                double area = Math.Abs((ax - avgX) * (data[j].Rate - ay) - (ax - data[j].Date.DayNumber) * (avgY - ay));
                if (area > maxArea)
                {
                    maxArea = area;
                    next = j;
                }
            }
            selected.Add(next);
            a = next;
        }
        return selected;
    }
}
