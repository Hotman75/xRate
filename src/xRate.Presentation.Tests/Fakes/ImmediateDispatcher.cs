using xRate.Presentation.Abstractions;

namespace xRate.Presentation.Tests.Fakes;

/// <summary>Dispatcher de test : exécute immédiatement, sur le thread appelant.</summary>
internal sealed class ImmediateDispatcher : IUiDispatcher
{
    public bool HasThreadAccess => true;

    public int PostCount { get; private set; }

    public bool Post(Action action)
    {
        ArgumentNullException.ThrowIfNull(action);
        PostCount++;
        action();
        return true;
    }
}
