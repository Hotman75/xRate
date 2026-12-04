namespace xRate.Presentation.Board;

/// <summary>État d'une paire de <see cref="DatedRatesSession"/>.</summary>
internal enum DatedEntryState
{
    /// <summary>Pas encore chargée.</summary>
    Loading,

    /// <summary>Taux daté disponible.</summary>
    Loaded,

    /// <summary>Aucun taux publié dans la fenêtre de la date.</summary>
    Missing,
}
