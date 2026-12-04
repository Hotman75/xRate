using xRate.Presentation.Abstractions;

namespace xRate.Presentation.Tests.Fakes;

/// <summary>Test clipboard reader: current text, selection copied by a simulated Ctrl+C.</summary>
internal sealed class FakeClipboardReader : IClipboardReader
{
    /// <summary>Clipboard text; null = empty or non-text.</summary>
    public string? Text { get; set; }

    /// <summary>Selected text that <see cref="TryCopySelection"/> puts on the clipboard; null = no selection.</summary>
    public string? Selection { get; set; }

    /// <summary>Exception thrown by <see cref="TryGetText"/> (clipboard held by another app).</summary>
    public Exception? ReadFailure { get; set; }

    public int SelectionCopies { get; private set; }

    public string? TryGetText() => ReadFailure is { } failure ? throw failure : Text;

    public bool TryCopySelection(TimeSpan timeout)
    {
        SelectionCopies++;
        if (Selection is null) return false;
        Text = Selection;
        return true;
    }
}
