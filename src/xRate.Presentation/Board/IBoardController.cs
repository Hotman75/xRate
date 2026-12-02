using xRate.Core.Currencies;
using xRate.Core.Settings;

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

    /// <summary>
    /// Ajoute une favorite en fin de liste (au plus <see cref="AppPreferences.MaxFavorites"/>, sans doublon,
    /// jamais la source). L'état ne change que si le résultat est <see cref="AddFavoriteResult.Added"/>.
    /// Après <c>Dispose</c>, renvoie <see cref="AddFavoriteResult.InvalidCode"/> sans rien faire.
    /// </summary>
    AddFavoriteResult AddFavorite(CurrencyCode code);

    /// <summary>
    /// Retire une favorite. L'épingle tombe si c'était la ligne épinglée ; si c'était la ligne sélectionnée,
    /// la sélection passe à la suivante (ou à la précédente si c'était la dernière). Renvoie false si absente.
    /// </summary>
    bool RemoveFavorite(CurrencyCode code);

    /// <summary>Déplace la favorite d'index <paramref name="fromIndex"/> vers <paramref name="toIndex"/>. False si un index est hors limites.</summary>
    bool MoveFavorite(int fromIndex, int toIndex);

    /// <summary>
    /// Rafraîchit les taux seulement s'ils sont périmés (même règle que <c>ConversionResult.IsStaleAt</c> :
    /// dernière synchro inconnue, plus vieille que <c>ConversionResult.StaleAfter</c> ou trop dans le futur).
    /// Ne relance rien si un rafraîchissement est déjà en cours (synchro du service ou <see cref="RefreshAsync"/>).
    /// Renvoie true si un rafraîchissement a été lancé.
    /// </summary>
    Task<bool> RefreshIfStaleAsync(CancellationToken ct = default);

    /// <summary>
    /// Phase 7b : convertit aux taux d'une date passée (<paramref name="date"/>) ou revient aux taux courants (null).
    /// Mode de session, jamais persisté ; jamais de repli silencieux sur les taux du jour. Visible dans <see cref="BoardState.Context"/>.
    /// </summary>
    void SetAsOf(DateOnly? date);
}
