using xRate.Core.Currencies;

namespace xRate.Presentation.Board;

/// <summary>
/// What drives the board amount: the source currency, or a pinned row
/// (typed in a row) with its code and amount.
/// </summary>
/// <param name="PinnedRow">Pinned row; null when the source drives.</param>
/// <param name="PinnedAmount">Amount typed in the pinned row; null when the source drives.</param>
public sealed record AmountDriver(CurrencyCode? PinnedRow, double? PinnedAmount)
{
    /// <summary>The source drives.</summary>
    public static AmountDriver Source { get; } = new(null, null);

    /// <summary>True when the source drives.</summary>
    public bool IsSource => PinnedRow is null;

    /// <summary>A pinned row drives with <paramref name="amount"/>.</summary>
    public static AmountDriver Row(CurrencyCode row, double amount) => new(row, amount);
}
