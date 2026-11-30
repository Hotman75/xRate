namespace xRate.Presentation.Board;

/// <summary>Cause de l'erreur de la saisie source (<see cref="BoardState.ErrorKind"/>).</summary>
public enum BoardInputError
{
    /// <summary>Aucune erreur (saisie valide, vide ou incomplète).</summary>
    None,

    /// <summary>Montant hors des limites de <c>AmountLimits</c>, ou résultat non fini (« Amount too high », v1.1).</summary>
    AmountTooHigh,

    /// <summary>Division par zéro (« 10/0 »).</summary>
    DivisionByZero,

    /// <summary>Expression illisible (aucun nombre exploitable).</summary>
    InvalidExpression,
}
