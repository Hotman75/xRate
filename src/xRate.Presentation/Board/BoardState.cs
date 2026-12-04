using xRate.Core.Board;
using xRate.Core.Currencies;

namespace xRate.Presentation.Board;

/// <summary>État immuable du tableau de conversion.</summary>
/// <param name="Source">Devise source.</param>
/// <param name="SourceText">Texte saisi pour le montant source.</param>
/// <param name="Amount">Montant source interprété ; null si la saisie est invalide.</param>
/// <param name="Driver">Ce qui pilote le montant (source ou ligne épinglée).</param>
/// <param name="Quotes">Rows: temporary currencies first (most recent first), then the favorites.</param>
/// <param name="Selected">Devise sélectionnée (détail, courbe) ; null si aucune.</param>
/// <param name="Error">Message d'erreur à afficher ; null si aucun.</param>
/// <param name="ErrorKind">Cause de <paramref name="Error"/> ; <see cref="BoardInputError.None"/> sans erreur.</param>
public sealed record BoardState(
    CurrencyCode Source,
    string SourceText,
    double? Amount,
    AmountDriver Driver,
    IReadOnlyList<FavoriteQuote> Quotes,
    CurrencyCode? Selected,
    string? Error,
    BoardInputError ErrorKind = BoardInputError.None)
{
    /// <summary>Phase 7b : contexte des taux (frais, date passée) ; <see cref="BoardRateContext.None"/> par défaut.</summary>
    public BoardRateContext Context { get; init; } = BoardRateContext.None;

    /// <summary>Phase 7b : total multi-devises saisi dans le montant source ; null pour une saisie simple.</summary>
    public BoardQuerySummary? Query { get; init; }

    /// <summary>
    /// True when a target typed in the source text could not be shown: temporary currencies full
    /// (docs/v2/RETOURS-TESTS.md §1.3). Cleared when the typed target changes or a temporary currency leaves.
    /// </summary>
    public bool TemporaryLimitReached { get; init; }

    /// <summary>Number of favorite rows in <see cref="Quotes"/> (temporary currencies excluded).</summary>
    public int FavoriteCount => Quotes.Count - TemporaryCount;

    /// <summary>Number of temporary rows in <see cref="Quotes"/> (<see cref="FavoriteQuote.IsTemporary"/>).</summary>
    public int TemporaryCount
    {
        get
        {
            int count = 0;
            foreach (var quote in Quotes)
            {
                if (quote.IsTemporary) count++;
            }
            return count;
        }
    }
}
