namespace xRate.Core.Parsing;

/// <summary>Limits applied to amounts typed by the user.</summary>
public static class AmountLimits
{
    /// <summary>Largest absolute amount accepted by the input parsers (1 000 000 000 000, inclusive).</summary>
    public const double MaxAbsoluteAmount = 1_000_000_000_000;

    /// <summary>True when <paramref name="amount"/> is finite and within <see cref="MaxAbsoluteAmount"/>.</summary>
    public static bool IsWithinLimit(double amount) => double.IsFinite(amount) && Math.Abs(amount) <= MaxAbsoluteAmount;
}
