using xRate.Presentation.Abstractions;

namespace xRate.Presentation.Tests.Fakes;

/// <summary>Fenêtres de test : visibilité en mémoire, appels enregistrés.</summary>
internal sealed class FakeShellWindows : IShellWindows
{
    public bool IsMainVisible { get; set; }

    public bool IsCompactVisible { get; set; }

    public List<string> Calls { get; } = [];

    public int ExitCount { get; private set; }

    public void ShowMain()
    {
        Calls.Add("ShowMain");
        IsMainVisible = true;
    }

    public void HideMain()
    {
        Calls.Add("HideMain");
        IsMainVisible = false;
    }

    public void ShowCompact()
    {
        Calls.Add("ShowCompact");
        IsCompactVisible = true;
    }

    public void HideCompact()
    {
        Calls.Add("HideCompact");
        IsCompactVisible = false;
    }

    public void Exit()
    {
        Calls.Add("Exit");
        ExitCount++;
    }
}
