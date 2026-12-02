using xRate.Core.Board;
using xRate.Core.Currencies;

namespace xRate.Presentation.Board;

/// <summary>État immuable du tableau de conversion.</summary>
/// <param name="Source">Devise source.</param>
/// <param name="SourceText">Texte saisi pour le montant source.</param>
/// <param name="Amount">Montant source interprété ; null si la saisie est invalide.</param>
/// <param name="Driver">Ce qui pilote le montant (source ou ligne épinglée).</param>
/// <param name="Quotes">Lignes des favorites.</param>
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
}
