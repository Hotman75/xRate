using System;
using Microsoft.UI.Dispatching;
using xRate.Presentation.Abstractions;

namespace xRate.App.Services;

/// <summary><see cref="IUiDispatcher"/> sur la <see cref="DispatcherQueue"/> du thread UI.</summary>
public sealed class WinUiDispatcher : IUiDispatcher
{
    private readonly DispatcherQueue _queue;

    public WinUiDispatcher(DispatcherQueue queue) =>
        _queue = queue ?? throw new ArgumentNullException(nameof(queue));

    /// <summary>Dispatcher du thread appelant (à créer sur le thread UI).</summary>
    public static WinUiDispatcher ForCurrentThread() =>
        new(DispatcherQueue.GetForCurrentThread()
            ?? throw new InvalidOperationException("WinUiDispatcher must be created on the UI thread."));

    public bool HasThreadAccess => _queue.HasThreadAccess;

    /// <summary>Planifie <paramref name="action"/> ; renvoie false si la file est arrêtée (fermeture de l'app).</summary>
    public bool Post(Action action)
    {
        ArgumentNullException.ThrowIfNull(action);
        return _queue.TryEnqueue(() => action());
    }
}
