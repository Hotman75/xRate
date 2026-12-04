namespace xRate.Presentation.Abstractions;

/// <summary>Notification icon menu item.</summary>
/// <param name="Id">Identifier returned by <see cref="ITrayMenuPresenter.Show"/> (ignored for a separator).</param>
/// <param name="Text">Displayed text (empty for a separator).</param>
/// <param name="IsEnabled">Item enabled.</param>
/// <param name="IsSeparator">Separator.</param>
public sealed record TrayMenuItem(int Id, string Text, bool IsEnabled = true, bool IsSeparator = false)
{
    /// <summary>Separator.</summary>
    public static TrayMenuItem Separator { get; } = new(0, string.Empty, false, true);
}
