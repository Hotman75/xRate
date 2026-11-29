using System;
using System.Globalization;

namespace xRate.Core.Helpers;

/// <summary>
/// Formats rates and amounts with an adaptive number of decimals:
/// at least <c>minDecimals</c> for normal values, and enough decimals for
/// small values to show about <see cref="SignificantDigits"/> significant digits
/// (e.g. 0.00002134 instead of 0.0000).
/// </summary>
public static class RateFormatter
{
    public const int SignificantDigits = 4;
    private const int MaxDecimals = 15;

    /// <summary>
    /// Display format with digit grouping (separators taken from <paramref name="provider"/>),
    /// equivalent to "N{minDecimals}" for normal values.
    /// </summary>
    public static string Format(double value, int minDecimals, IFormatProvider provider)
    {
        // Standard format for normal values: custom formats are limited to 15 significant
        // digits and would lose precision on very large values.
        if (NeedsExtraDecimals(value, minDecimals, out int min))
            return value.ToString(BuildPattern("#,##0", value, min), provider);
        return value.ToString("N" + min, provider);
    }

    /// <summary>
    /// Raw format without digit grouping, invariant culture (for copy / text boxes),
    /// equivalent to "F{minDecimals}" for normal values.
    /// </summary>
    public static string FormatRaw(double value, int minDecimals)
    {
        if (NeedsExtraDecimals(value, minDecimals, out int min))
            return value.ToString(BuildPattern("0", value, min), CultureInfo.InvariantCulture);
        return value.ToString("F" + min, CultureInfo.InvariantCulture);
    }

    private static bool NeedsExtraDecimals(double value, int minDecimals, out int clampedMin)
    {
        clampedMin = Math.Clamp(minDecimals, 0, MaxDecimals);
        return GetDecimals(value, clampedMin) > clampedMin;
    }

    /// <summary>
    /// Raw format with optional decimals, invariant culture: equivalent to "0.####"
    /// (with <paramref name="maxNormalDecimals"/> '#') for normal values, extended for small values.
    /// </summary>
    public static string FormatRawTrimmed(double value, int maxNormalDecimals)
        => value.ToString(BuildPattern("0", value, 0, maxNormalDecimals), CultureInfo.InvariantCulture);

    /// <summary>Number of decimals needed to show the value with enough precision.</summary>
    public static int GetDecimals(double value, int minDecimals)
    {
        minDecimals = Math.Clamp(minDecimals, 0, MaxDecimals);
        double abs = Math.Abs(value);
        if (double.IsNaN(abs) || double.IsInfinity(abs) || abs == 0 || abs >= 1) return minDecimals;

        int magnitude = (int)Math.Floor(Math.Log10(abs));
        int needed = SignificantDigits - 1 - magnitude;
        return Math.Clamp(needed, minDecimals, MaxDecimals);
    }

    // Mandatory decimals ("0") up to minDecimals, optional ones ("#") beyond,
    // so normal values keep their current fixed decimals and trailing zeros
    // added for small values are trimmed.
    private static string BuildPattern(string integerPart, double value, int minDecimals)
        => BuildPattern(integerPart, value, minDecimals, minDecimals);

    private static string BuildPattern(string integerPart, double value, int minDecimals, int normalDecimals)
    {
        minDecimals = Math.Clamp(minDecimals, 0, MaxDecimals);
        int decimals = Math.Max(minDecimals, GetDecimals(value, normalDecimals));
        if (decimals == 0) return integerPart;
        return integerPart + "." + new string('0', minDecimals) + new string('#', decimals - minDecimals);
    }
}
