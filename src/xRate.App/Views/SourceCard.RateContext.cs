using Microsoft.UI.Xaml;
using Windows.Foundation;

namespace xRate.App.Views;

/// <summary>
/// Phase 7b entries of the "…" menu: "Fees and custom rates…" and "Convert at a past date…". The card only raises
/// the requests; the host (<see cref="MainView"/>) opens the fee / date flyouts. The argument is the anchor element.
/// </summary>
public sealed partial class SourceCard
{
    /// <summary>"Fees and custom rates…" chosen; the argument is the "…" button (anchor of the fee flyout).</summary>
    public event TypedEventHandler<SourceCard, FrameworkElement>? FeesRequested;

    /// <summary>"Convert at a past date…" chosen; the argument is the "…" button (anchor of the date flyout).</summary>
    public event TypedEventHandler<SourceCard, FrameworkElement>? PastDateRequested;

    private void OnFeesClick(object sender, RoutedEventArgs e) => FeesRequested?.Invoke(this, MoreButton);

    private void OnPastDateClick(object sender, RoutedEventArgs e) => PastDateRequested?.Invoke(this, MoreButton);
}
