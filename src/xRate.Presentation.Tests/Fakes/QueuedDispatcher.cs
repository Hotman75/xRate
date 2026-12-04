using xRate.Presentation.Abstractions;

namespace xRate.Presentation.Tests.Fakes;

/// <summary>Test "off UI thread" dispatcher: actions wait for <see cref="RunAll"/>.</summary>
internal sealed class QueuedDispatcher : IUiDispatcher
{
    private readonly Queue<Action> _queue = new();

    /// <summary>Simulated UI thread access; false = the caller is on another thread.</summary>
    public bool HasThreadAccess { get; set; }

    /// <summary>Queue shut down (simulated app closing): <see cref="Post"/> refuses actions.</summary>
    public bool IsShutDown { get; set; }

    public int Pending => _queue.Count;

    public bool Post(Action action)
    {
        ArgumentNullException.ThrowIfNull(action);
        if (IsShutDown) return false;
        _queue.Enqueue(action);
        return true;
    }

    /// <summary>Runs the pending actions "on the UI thread".</summary>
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
