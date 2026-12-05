using xRate.Core.Board;
using xRate.Core.Conversions;
using xRate.Core.Currencies;
using xRate.Presentation.Board;

namespace xRate.Presentation.Conversions;

/// <summary>
/// Builds a <see cref="ConversionReceipt"/> from what the app or the extension has at hand: a conversion outcome
/// (notification, quick convert, palette), a history entry, or a favorites row of the board. Pure.
/// </summary>
public static class ConversionReceipts
{
    /// <summary>
    /// Receipt of a successful outcome; null on failure or without result. <paramref name="ratesSource"/>: provider
    /// name ("Frankfurter"); <paramref name="issuedAt"/>: local time of the conversion (null to leave it out).
    /// </summary>
    public static ConversionReceipt? FromOutcome(ConversionOutcome outcome, string? ratesSource, DateTimeOffset? issuedAt)
    {
        ArgumentNullException.ThrowIfNull(outcome);
        if (!outcome.IsSuccess || outcome.Total is not { } total || outcome.Target is not { } target) return null;

        bool mixed = outcome.Source is null || outcome.Amount is null;
        CurrencyCode source = outcome.Source ?? target;
        return new ConversionReceipt(outcome.Amount ?? total, source.Value, total, target.Value)
        {
            MixedExpression = mixed ? outcome.Expression : null,
            Rate = mixed ? null : outcome.Rate,
            RatesDate = outcome.DisplayDate,
            RatesSource = ratesSource,
            FeePercent = outcome.FeePercent,
            UsesCustomRate = outcome.UsesCustomRate,
            IssuedAt = issuedAt,
        };
    }

    /// <summary>
    /// Receipt of a history entry. The issue time is the entry's time in <paramref name="zone"/>; the rates date is
    /// the past date of a dated conversion (current rates did not record their date).
    /// </summary>
    public static ConversionReceipt FromRecord(ConversionRecord record, TimeZoneInfo zone, string? ratesSource = null)
    {
        ArgumentNullException.ThrowIfNull(record);
        ArgumentNullException.ThrowIfNull(zone);
        bool mixed = string.Equals(record.From, record.To, StringComparison.OrdinalIgnoreCase);
        return new ConversionReceipt(record.Amount, record.From, record.Result, record.To)
        {
            MixedExpression = mixed ? record.Expression : null,
            Rate = mixed ? null : record.Rate,
            RatesDate = record.AsOf,
            RatesSource = ratesSource,
            FeePercent = record.FeePercent,
            IssuedAt = TimeZoneInfo.ConvertTime(record.AtUtc, zone),
        };
    }

    /// <summary>
    /// Receipt of the favorites row <paramref name="code"/>: source amount of the board = row amount, row rate,
    /// board fee, rates date (past date of a dated board, otherwise <paramref name="currentRatesDate"/>). Null when the
    /// row is missing or has no amount yet.
    /// </summary>
    public static ConversionReceipt? FromBoardRow(
        BoardState state, CurrencyCode code, DateOnly? currentRatesDate, string? ratesSource, DateTimeOffset? issuedAt)
    {
        ArgumentNullException.ThrowIfNull(state);
        if (state.Amount is not { } amount) return null;
        FavoriteQuote? quote = null;
        foreach (FavoriteQuote q in state.Quotes)
        {
            if (q.Currency.Code == code)
            {
                quote = q;
                break;
            }
        }
        if (quote is not { Amount: { } result }) return null;

        BoardRateContext context = state.Context;
        return new ConversionReceipt(amount, state.Source.Value, result, code.Value)
        {
            Rate = quote.Rate,
            RatesDate = context.EffectiveDate ?? context.AsOf ?? currentRatesDate,
            RatesSource = ratesSource,
            FeePercent = context.FeePercent,
            IssuedAt = issuedAt,
        };
    }
}
