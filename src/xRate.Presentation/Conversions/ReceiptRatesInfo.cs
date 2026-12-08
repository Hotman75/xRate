namespace xRate.Presentation.Conversions;

/// <summary>
/// What a receipt needs beyond the conversion itself: date of the current rates, provider name and local time.
/// </summary>
/// <param name="RatesDate">Publication date of the current rates; null when unknown.</param>
/// <param name="RatesSource">Provider name ("Frankfurter"); null when unknown.</param>
/// <param name="Now">Local time of the copy; null to leave it out of the receipt.</param>
public sealed record ReceiptRatesInfo(DateOnly? RatesDate, string? RatesSource, DateTimeOffset? Now)
{
    /// <summary>Nothing known.</summary>
    public static ReceiptRatesInfo None { get; } = new(null, null, null);
}
