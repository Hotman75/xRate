namespace xRate.Presentation.Abstractions;

/// <summary>Accès au thread UI, sans dépendance à WinUI (DispatcherQueue côté app).</summary>
public interface IUiDispatcher
{
    /// <summary>True si l'appelant est déjà sur le thread UI.</summary>
    bool HasThreadAccess { get; }

    /// <summary>
    /// Planifie <paramref name="action"/> sur le thread UI. False si elle n'a pas pu être mise en file
    /// (file arrêtée à la fermeture de l'app) : elle ne s'exécutera jamais.
    /// </summary>
    bool Post(Action action);
}
