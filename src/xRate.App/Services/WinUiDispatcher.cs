using System;
using Microsoft.UI.Dispatching;
using xRate.Presentation.Abstractions;

namespace xRate.App.Services;

/// <summary><see cref="IUiDispatcher"/> on the <see cref="DispatcherQueue"/> of the UI thread.</summary>
public sealed class WinUiDispatcher : IUiDispatcher
{
    private readonly DispatcherQueue _queue;

    public WinUiDispatcher(DispatcherQueue queue) =>
        _queue = queue ?? throw new ArgumentNullException(nameof(queue));

    /// <summary>Dispatcher of the calling thread (to create on the UI thread).</summary>
    public static WinUiDispatcher ForCurrentThread() =>
        new(DispatcherQueue.GetForCurrentThread()
            ?? throw new InvalidOperationException("WinUiDispatcher must be created on the UI thread."));

    public bool HasThreadAccess => _queue.HasThreadAccess;

    /// <summary>Schedules <paramref name="action"/>; returns false if the queue is shut down (app closing).</summary>
    public bool Post(Action action)
    {
        ArgumentNullException.ThrowIfNull(action);
        return _queue.TryEnqueue(() => action());
    }
}
