using xRate.Core.Currencies;

namespace xRate.Presentation.Board;

/// <summary>Pilote le tableau de conversion (source, montant, favorites, sélection).</summary>
public interface IBoardController
{
    /// <summary>État courant.</summary>
    BoardState State { get; }

    /// <summary>Levé quand <see cref="State"/> change, toujours sur le thread UI.</summary>
    event EventHandler? StateChanged;

    /// <summary>Remplace le texte du montant source (la source redevient pilote).</summary>
    void SetSourceText(string text);

    /// <summary>
    /// Saisie dans une ligne : épingle <paramref name="row"/> comme pilote.
    /// Renvoie false si le texte est invalide ; l'état reste alors inchangé.
    /// </summary>
    bool SetRowText(CurrencyCode row, string text);

    /// <summary>Change la devise source.</summary>
    void SetSource(CurrencyCode code);

    /// <summary>Échange la source et la devise sélectionnée.</summary>
    void Swap();

    /// <summary>Sélectionne une devise.</summary>
    void Select(CurrencyCode code);

    /// <summary>Rafraîchit les taux puis recalcule l'état.</summary>
    Task RefreshAsync(CancellationToken ct);
}
