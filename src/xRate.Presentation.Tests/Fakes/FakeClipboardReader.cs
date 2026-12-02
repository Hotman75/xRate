using xRate.Presentation.Abstractions;

namespace xRate.Presentation.Tests.Fakes;

/// <summary>Lecteur de presse-papiers de test : texte courant, sélection copiée par Ctrl+C simulé.</summary>
internal sealed class FakeClipboardReader : IClipboardReader
{
    /// <summary>Texte du presse-papiers ; null = vide ou non textuel.</summary>
    public string? Text { get; set; }

    /// <summary>Texte sélectionné que <see cref="TryCopySelection"/> place dans le presse-papiers ; null = aucune sélection.</summary>
    public string? Selection { get; set; }

    /// <summary>Exception levée par <see cref="TryGetText"/> (presse-papiers tenu par une autre appli).</summary>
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
