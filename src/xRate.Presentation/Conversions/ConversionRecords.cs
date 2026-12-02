using System.Globalization;
using xRate.Core.Board;
using xRate.Core.Conversions;
using xRate.Presentation.Board;
using xRate.Presentation.Formatting;

namespace xRate.Presentation.Conversions;

/// <summary>Builds the <see cref="ConversionRecord"/> of a board state or of a free-text conversion (phase 7b §2.5). Pure.</summary>
public static class ConversionRecords
{
    /// <summary>
    /// Record of a successful <paramref name="outcome"/>; null otherwise. Mixed currencies ("100 usd + 50 gbp") have
    /// no single source: the record then holds the total in the target (From = To, rate 1) and the typed expression.
    /// </summary>
    public static ConversionRecord? FromOutcome(ConversionOutcome outcome, ConversionOrigin origin, DateTimeOffset atUtc)
    {
        ArgumentNullException.ThrowIfNull(outcome);
        if (!outcome.IsSuccess || outcome.Total is not { } total || outcome.Target is not { } target) return null;

        bool single = outcome.Source is not null && outcome.Amount is not null && outcome.Rate is not null;
        return new ConversionRecord(
            atUtc,
            outcome.Expression,
            single ? outcome.Source!.Value.Value : target.Value,
            target.Value,
            single ? outcome.Amount!.Value : total,
            total,
            single ? outcome.Rate!.Value : 1,
            outcome.AsOf,
            outcome.FeePercent,
            origin);
    }

    /// <summary>
    /// Record of the board conversion: source amount → selected favorite (else the first converted row); null without
    /// a valid amount, an error or a converted row. A pinned row gives the source amount as expression.
    /// </summary>
    public static ConversionRecord? FromBoard(BoardState state, DateTimeOffset atUtc, CultureInfo culture)
    {
        ArgumentNullException.ThrowIfNull(state);
        if (state.Error is not null || state.ErrorKind != BoardInputError.None) return null;
        if (state.Amount is not { } amount || amount == 0 || !double.IsFinite(amount)) return null;
        if (TargetRow(state) is not { Amount: { } result, Rate: { } rate } row) return null;

        string expression = state.Driver.IsSource && !string.IsNullOrWhiteSpace(state.SourceText)
            ? state.SourceText.Trim()
            : RoundTripAmountFormatter.Format(amount, culture ?? CultureInfo.InvariantCulture);
        return new ConversionRecord(
            atUtc,
            expression,
            state.Source.Value,
            row.Currency.Code.Value,
            amount,
            result,
            rate,
            state.Context.AsOf,
            state.Context.FeePercent,
            ConversionOrigin.Board);
    }

    private static FavoriteQuote? TargetRow(BoardState state)
    {
        if (state.Selected is { } selected)
        {
            foreach (var quote in state.Quotes)
            {
                if (quote.Currency.Code == selected) return quote.Amount is null ? null : quote;
            }
        }
        foreach (var quote in state.Quotes)
        {
            if (quote.Amount is not null) return quote;
        }
        return null;
    }
}
