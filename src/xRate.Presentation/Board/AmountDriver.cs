using xRate.Core.Currencies;

namespace xRate.Presentation.Board;

/// <summary>
/// Ce qui pilote le montant du tableau : la devise source, ou une ligne épinglée
/// (saisie dans une ligne) avec son code et son montant.
/// </summary>
/// <param name="PinnedRow">Ligne épinglée ; null quand la source pilote.</param>
/// <param name="PinnedAmount">Montant saisi dans la ligne épinglée ; null quand la source pilote.</param>
public sealed record AmountDriver(CurrencyCode? PinnedRow, double? PinnedAmount)
{
    /// <summary>La source pilote.</summary>
    public static AmountDriver Source { get; } = new(null, null);

    /// <summary>True quand la source pilote.</summary>
    public bool IsSource => PinnedRow is null;

    /// <summary>Une ligne épinglée pilote avec <paramref name="amount"/>.</summary>
    public static AmountDriver Row(CurrencyCode row, double amount) => new(row, amount);
}
