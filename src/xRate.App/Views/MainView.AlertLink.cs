using System.Linq;
using Microsoft.UI.Dispatching;
using xRate.Core.Currencies;

namespace xRate.App.Views;

/// <summary>
/// <c>xrate://alert?from=…&amp;to=…&amp;rate=…</c>: alert creation editor for source → <c>to</c>, threshold prefilled,
/// in a flyout anchored to the row of <c>to</c> (the favorites list when the row is absent or not realized).
/// </summary>
public sealed partial class MainView
{
    /// <summary>
    /// Opens the alert editor for the source → <paramref name="quote"/> (call after the pair was opened on the board).
    /// Low priority: the list shows the added or selected row first, and the window finishes its activation.
    /// </summary>
    public void OpenAlertEditor(CurrencyCode quote, double? threshold)
    {
        if (_alerts is null) return;
        DispatcherQueue.TryEnqueue(DispatcherQueuePriority.Low, () =>
        {
            if (XamlRoot is null || _alerts?.BeginCreate(quote, threshold) is not { } editor) return;
            var row = _favorites?.Rows.FirstOrDefault(r => r.Code == quote);
            AlertEditorPresenter.Show((row is null ? null : FindRowContainer(row)) ?? FavoritesView, editor);
        });
    }
}
