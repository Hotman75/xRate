using xRate.Presentation.Abstractions;

namespace xRate.Presentation.Tests.Fakes;

/// <summary>Dispatcher de test « hors thread UI » : les actions attendent <see cref="RunAll"/>.</summary>
internal sealed class QueuedDispatcher : IUiDispatcher
{
    private readonly Queue<Action> _queue = new();

    /// <summary>Accès au thread UI simulé ; false = l'appelant est sur un autre thread.</summary>
    public bool HasThreadAccess { get; set; }

    /// <summary>File arrêtée (fermeture de l'app simulée) : <see cref="Post"/> refuse les actions.</summary>
    public bool IsShutDown { get; set; }

    public int Pending => _queue.Count;

    public bool Post(Action action)
    {
        ArgumentNullException.ThrowIfNull(action);
        if (IsShutDown) return false;
        _queue.Enqueue(action);
        return true;
    }

    /// <summary>Exécute les actions en attente « sur le thread UI ».</summary>
    public void RunAll()
    {
        bool previous = HasThreadAccess;
        HasThreadAccess = true;
        try
        {
            while (_queue.TryDequeue(out var action)) action();
        }
        finally
        {
            HasThreadAccess = previous;
        }
    }
}
