using System;

namespace xRate.App.Controls;

/// <summary>
/// Conversions between <see cref="DateOnly"/> (ViewModels, Core) and the <see cref="DateTimeOffset"/> of
/// CalendarDatePicker (phase 7b: custom chart range, past date). Calendar dates only: the picker's time and offset
/// are ignored, the date is read as shown.
/// </summary>
internal static class CalendarDates
{
    /// <summary>Picker value of <paramref name="date"/> (local midnight); null stays null.</summary>
    public static DateTimeOffset? ToPicker(DateOnly? date) =>
        date is { } d ? new DateTimeOffset(d.ToDateTime(TimeOnly.MinValue), TimeZoneInfo.Local.GetUtcOffset(d.ToDateTime(TimeOnly.MinValue))) : null;

    /// <summary>Picker value of <paramref name="date"/> (bounds MinDate / MaxDate).</summary>
    public static DateTimeOffset ToPicker(DateOnly date) => ToPicker((DateOnly?)date)!.Value;

    /// <summary>Date shown by the picker; null when empty.</summary>
    public static DateOnly? FromPicker(DateTimeOffset? value) =>
        value is { } v ? DateOnly.FromDateTime(v.DateTime) : null;
}
