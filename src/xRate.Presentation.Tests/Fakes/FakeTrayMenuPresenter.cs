using xRate.Presentation.Abstractions;

namespace xRate.Presentation.Tests.Fakes;

/// <summary>Menu de test : mémorise le dernier affichage.</summary>
internal sealed class FakeTrayMenuPresenter : ITrayMenuPresenter
{
    public IReadOnlyList<TrayMenuItem>? LastItems { get; private set; }

    public ScreenPoint? LastPoint { get; private set; }

    public int ShowCount { get; private set; }

    public void Show(IReadOnlyList<TrayMenuItem> items, ScreenPoint at)
    {
        ShowCount++;
        LastItems = items;
        LastPoint = at;
    }
}
