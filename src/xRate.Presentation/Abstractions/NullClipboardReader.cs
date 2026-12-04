namespace xRate.Presentation.Abstractions;

/// <summary><see cref="IClipboardReader"/> that reads nothing (demo mode, tests, before the app implementation).</summary>
public sealed class NullClipboardReader : IClipboardReader
{
    public static NullClipboardReader Instance { get; } = new();

    public string? TryGetText() => null;

    public bool TryCopySelection(TimeSpan timeout) => false;
}
