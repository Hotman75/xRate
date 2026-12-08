using System;

namespace xRate.Presentation.Windowing;

/// <summary>Widths of the parts of a favorite row between its flag and its copy button.</summary>
public readonly record struct FavoriteRowWidths(double Name, double Sparkline, double Amount);

/// <summary>
/// Shares the width of a favorite row between the name, the mini curve and the amount. The amount keeps
/// <see cref="MinAmountWidth"/> (curves aligned from row to row); a longer one takes, in this order, the blank space,
/// the place of the curve, then the place of the name down to the currency code. Only then is it cut by "…".
/// </summary>
public static class FavoriteRowLayout
{
    /// <summary>Width always reserved for the amount and the change.</summary>
    public const double MinAmountWidth = 104;

    /// <param name="available">Width to share.</param>
    /// <param name="name">Width of the full name block (code line and currency name).</param>
    /// <param name="code">Width of the code line alone: never given to the amount.</param>
    /// <param name="sparkline">Width of the mini curve with its margin; 0 when hidden in the settings.</param>
    /// <param name="amount">Width of the full amount.</param>
    public static FavoriteRowWidths Share(double available, double name, double code, double sparkline, double amount)
    {
        if (amount > MinAmountWidth)
        {
            if (name + sparkline + amount > available) sparkline = 0;
            amount = Math.Max(MinAmountWidth, Math.Min(amount, available - code));
        }
        else
        {
            amount = MinAmountWidth;
        }
        return new FavoriteRowWidths(Math.Max(0, available - sparkline - amount), sparkline, amount);
    }
}
