namespace xRate.Presentation.Abstractions;

/// <summary>Shows the notification icon menu (native menu today, XAML window possible later).</summary>
public interface ITrayMenuPresenter
{
    /// <summary>Shows <paramref name="items"/> at <paramref name="at"/>; the choice is reported by the implementation.</summary>
    void Show(IReadOnlyList<TrayMenuItem> items, ScreenPoint at);
}
