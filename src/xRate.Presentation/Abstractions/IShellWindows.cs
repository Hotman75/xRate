namespace xRate.Presentation.Abstractions;

/// <summary>Fenêtres de l'application (principale et compacte), pilotées par le coordinateur du shell.</summary>
public interface IShellWindows
{
    bool IsMainVisible { get; }

    bool IsCompactVisible { get; }

    void ShowMain();

    void HideMain();

    void ShowCompact();

    void HideCompact();

    /// <summary>Sortie de l'application (retrait icône, raccourci, flush des préférences).</summary>
    void Exit();
}
