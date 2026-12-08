using System;
using System.Diagnostics;
using System.Linq;
using Microsoft.UI.Dispatching;
using Microsoft.UI.Xaml;
using xRate.Core.Currencies;
using xRate.Presentation.ViewModels;

namespace xRate.App.Views;

/// <summary>
/// <c>xrate://alert?from=…&amp;to=…&amp;rate=…</c>: alert creation editor for <c>from</c> → <c>to</c>, threshold
/// prefilled, in a flyout anchored to the row of <c>to</c> when the board shows that pair (the favorites list
/// otherwise, or when the row is not realized). On a cold start the screen may not be in the tree yet: the editor
/// waits for <see cref="FrameworkElement.Loaded"/>.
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
        ShowAlertEditorWhenReady(alerts => alerts.BeginCreate(quote, threshold), quote, rowSource: null);
    }

    /// <summary>
    /// Opens the alert editor for <paramref name="base"/> → <paramref name="quote"/> without touching the board (source
    /// and favorites unchanged). Low priority, like <see cref="OpenAlertEditor(CurrencyCode, double?)"/>.
    /// </summary>
    public void OpenAlertEditor(CurrencyCode @base, CurrencyCode quote, double? threshold)
    {
        if (_alerts is null) return;
        ShowAlertEditorWhenReady(
            alerts => alerts.BeginCreate(@base, quote, threshold),
            quote, rowSource: @base);
    }

    /// <summary>
    /// Enqueues the editor at low priority; when the screen has no <see cref="UIElement.XamlRoot"/> yet (cold start
    /// through the link), waits for <see cref="FrameworkElement.Loaded"/> once. A failure is logged, never thrown
    /// from the dispatcher callback.
    /// </summary>
    private void ShowAlertEditorWhenReady(Func<AlertsViewModel, AlertEditorViewModel?> begin, CurrencyCode quote, CurrencyCode? rowSource)
    {
        DispatcherQueue.TryEnqueue(DispatcherQueuePriority.Low, () =>
        {
            try
            {
                if (XamlRoot is not null)
                {
                    ShowAlertEditor(begin, quote, rowSource);
                    return;
                }

                RoutedEventHandler? onLoaded = null;
                onLoaded = (_, _) =>
                {
                    Loaded -= onLoaded;
                    DispatcherQueue.TryEnqueue(DispatcherQueuePriority.Low, () =>
                    {
                        try
                        {
                            if (XamlRoot is not null) ShowAlertEditor(begin, quote, rowSource);
                        }
                        catch (Exception ex)
                        {
                            Debug.WriteLine($"MainView: alert editor not opened: {ex.Message}");
                        }
                    });
                };
                Loaded += onLoaded;
            }
            catch (Exception ex)
            {
                Debug.WriteLine($"MainView: alert editor not opened: {ex.Message}");
            }
        });
    }

    /// <summary>
    /// Editor anchored to the row of <paramref name="quote"/> when it shows the pair (any source when
    /// <paramref name="rowSource"/> is null, otherwise only when the board source is <paramref name="rowSource"/>);
    /// to the favorites list otherwise.
    /// </summary>
    private void ShowAlertEditor(Func<AlertsViewModel, AlertEditorViewModel?> begin, CurrencyCode quote, CurrencyCode? rowSource)
    {
        if (_alerts is not { } alerts || begin(alerts) is not { } editor) return;
        bool rowShowsPair = rowSource is not { } source || SourceCardView.ViewModel?.Code == source;
        var row = rowShowsPair ? _favorites?.Rows.FirstOrDefault(r => r.Code == quote) : null;
        AlertEditorPresenter.Show((row is null ? null : FindRowContainer(row)) ?? FavoritesView, editor);
    }
}
