using xRate.Presentation.Abstractions;

namespace xRate.Presentation.Tests.Fakes;

/// <summary>Test dispatcher: runs immediately, on the calling thread.</summary>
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
