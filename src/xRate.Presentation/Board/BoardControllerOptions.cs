using System.Globalization;
using xRate.Core.Helpers;
using xRate.Presentation.Conversions;

namespace xRate.Presentation.Board;

/// <summary>Settings of <see cref="BoardController"/> (texts and formatting injected by the app).</summary>
public sealed class BoardControllerOptions
{
    /// <summary>
    /// Formats the computed source amount when a row is pinned (source card text and
    /// LastAmountText). Null = <see cref="DefaultFormatAmount"/>; the app may plug in its AmountFormatter.
    /// </summary>
    public Func<double, string>? FormatAmount { get; init; }

    /// <summary>Error shown when the amount exceeds the limits (v1.1).</summary>
    public string AmountTooHighText { get; init; } = "Amount too high";

    /// <summary>Error shown for a division by zero ("10/0").</summary>
    public string DivisionByZeroText { get; init; } = "Can't divide by zero";

    /// <summary>Error shown for an unreadable expression.</summary>
    public string InvalidExpressionText { get; init; } = "Invalid expression";

    /// <summary>Source text when no amount has been remembered.</summary>
    public string DefaultAmountText { get; init; } = "1";

    /// <summary>Clock for rate staleness (<see cref="IBoardController.RefreshIfStaleAsync"/>); null = system clock.</summary>
    public TimeProvider? TimeProvider { get; init; }

    /// <summary>Error for an unreadable date clause ("... on 2024-13-45").</summary>
    public string InvalidDateText { get; init; } = "Invalid date";

    /// <summary>Error for a future date (input or <see cref="IBoardController.SetAsOf"/>).</summary>
    public string DateInFutureText { get; init; } = "Date is in the future";

    /// <summary>Error for a date before Jan 4, 1999.</summary>
    public string NoRatesBeforeText { get; init; } = "No rates before Jan 4, 1999";

    /// <summary>
    /// "No rate for {code} on {date}" (<see cref="BoardRateContext.DatedError"/>); null = <see cref="DefaultNoRateForOn"/>.
    /// Arguments: currency code, date formatted by <see cref="FormatDate"/>.
    /// </summary>
    public Func<string, string, string>? NoRateForOnText { get; init; }

    /// <summary>Dates of the messages ("Mar 1, 2024"); null = <see cref="DefaultFormatDate"/>.</summary>
    public Func<DateOnly, string>? FormatDate { get; init; }

    /// <summary>"No rate for {code} on {date}" in English.</summary>
    public static string DefaultNoRateForOn(string code, string date) => $"No rate for {code} on {date}";

    /// <summary>Date in <see cref="UserCulture.Current"/> ("Mar 1, 2024", <see cref="ConversionDateFormatter.LongDate"/>).</summary>
    public static string DefaultFormatDate(DateOnly date) => ConversionDateFormatter.LongDate(date, UserCulture.Current);

    /// <summary>Default formatting, in <see cref="UserCulture.Current"/>, without thousands separator.</summary>
    public static string DefaultFormatAmount(double value)
    {
        CultureInfo culture = UserCulture.Current;
        string format = value == 0 || Math.Abs(value) >= 1 ? "0.##" : "0.########";
        return value.ToString(format, culture);
    }
}
