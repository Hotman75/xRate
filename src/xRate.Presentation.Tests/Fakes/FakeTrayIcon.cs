using xRate.Presentation.Abstractions;

namespace xRate.Presentation.Tests.Fakes;

/// <summary>Icône de notification de test.</summary>
internal sealed class FakeTrayIcon : ITrayIcon
{
    private bool _isVisible;

    public bool IsVisible
    {
        get => _isVisible;
        set
        {
            _isVisible = value;
            VisibilityChanges.Add(value);
        }
    }

    /// <summary>Valeurs successives affectées à <see cref="IsVisible"/>.</summary>
    public List<bool> VisibilityChanges { get; } = [];

    public string? ToolTip { get; private set; }

    public event EventHandler? Activated;

    public event EventHandler<ScreenPoint>? MenuRequested;

    public void SetToolTip(string text) => ToolTip = text;

    public void Activate() => Activated?.Invoke(this, EventArgs.Empty);

    public void RequestMenu(ScreenPoint at) => MenuRequested?.Invoke(this, at);
}
