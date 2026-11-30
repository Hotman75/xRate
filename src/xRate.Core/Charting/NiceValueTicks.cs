namespace xRate.Core.Charting;

/// <summary>"Nice" rounded values (steps 1, 2, 2.5, 5 x 10^n) inside a value range, for the Y grid.</summary>
internal static class NiceValueTicks
{
    private const int MinTicks = 3, MaxTicks = 4;
    private const double Epsilon = 1e-9;
    private static readonly double[] Mantissas = [1, 2, 2.5, 5];

    /// <summary>3-4 ascending values within [<paramref name="low"/>, <paramref name="high"/>] and the decimals needed to show them.</summary>
    public static (List<double> Values, int Decimals) Compute(double low, double high)
    {
        if (!double.IsFinite(low) || !double.IsFinite(high) || high <= low)
            return ([], 0);

        double range = high - low;
        int exponent = (int)Math.Floor(Math.Log10(range));
        // Stride 2 = every other tick of a step giving 5 ticks (e.g. 1.075, 1.085, 1.095 when 0.005 gives 5 and 0.01 only 2).
        (double Step, int Decimals, int Stride)? best = null;
        (double Step, int Decimals, int Count)? fallback = null;

        for (int e = exponent - 2; e <= exponent + 1; e++)
        {
            foreach (double m in Mantissas)
            {
                double step = m * Math.Pow(10, e);
                int decimals = Math.Max(0, -e) + (m == 2.5 ? 1 : 0);
                int count = Count(low, high, step);
                int stride = count is >= MinTicks and <= MaxTicks ? 1 : count == 5 ? 2 : 0;
                if (stride > 0)
                {
                    // Keep the largest effective step (fewest labels, roundest values); plain steps win ties.
                    double effective = step * stride;
                    double bestEffective = best is { } b ? b.Step * b.Stride : 0;
                    bool larger = effective > bestEffective * (1 + Epsilon);
                    bool samePlain = stride == 1 && Math.Abs(effective - bestEffective) <= bestEffective * Epsilon;
                    if (best is null || larger || samePlain)
                        best = (step, decimals, stride);
                }
                else if (count >= 2 && (fallback is null || Math.Abs(count - 3.5) < Math.Abs(fallback.Value.Count - 3.5)))
                {
                    fallback = (step, decimals, count);
                }
            }
        }

        var chosen = best ?? (fallback is { } f ? (f.Step, f.Decimals, 1) : null);
        if (chosen is null) return ([], 0);

        var (s, d, strideChosen) = chosen.Value;
        long first = (long)Math.Ceiling(low / s - Epsilon);
        long last = (long)Math.Floor(high / s + Epsilon);
        var values = new List<double>((int)(last - first + 1));
        for (long k = first; k <= last; k += strideChosen)
            values.Add(Math.Round(k * s, Math.Min(d, 15)));
        return (values, d);
    }

    private static int Count(double low, double high, double step) =>
        (int)(Math.Floor(high / step + Epsilon) - Math.Ceiling(low / step - Epsilon) + 1);
}
