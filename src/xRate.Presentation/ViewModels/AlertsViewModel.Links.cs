using xRate.Core.Alerts;
using xRate.Core.Currencies;
using xRate.Core.Helpers;
using xRate.Presentation.Formatting;

namespace xRate.Presentation.ViewModels;

/// <summary>Alert editor opened by a link (<c>xrate://alert?from=…&amp;to=…&amp;rate=…</c>).</summary>
public sealed partial class AlertsViewModel
{
    /// <summary>
    /// <see cref="BeginCreate(CurrencyCode)"/> with the threshold prefilled with <paramref name="threshold"/> instead of
    /// the current rate (kept when it is null, not finite or not positive). Shown in a Flyout by the main screen.
    /// </summary>
    public AlertEditorViewModel? BeginCreate(CurrencyCode quote, double? threshold)
    {
        return Prefill(BeginCreate(quote), threshold);
    }

    /// <summary>
    /// Editor for <paramref name="base"/> → <paramref name="quote"/> whatever the board shows: the link opens the
    /// editor without changing the source nor adding a favorite. Threshold prefilled like
    /// <see cref="BeginCreate(CurrencyCode, double?)"/>; current rate from the board when it shows the pair, otherwise
    /// from the rate lookup. Null when a code is empty, both codes are the same, or the list is full (announced).
    /// </summary>
    public AlertEditorViewModel? BeginCreate(CurrencyCode @base, CurrencyCode quote, double? threshold)
    {
        if (@base.IsEmpty) return null;
        return Prefill(BeginCreate(@base, quote, inline: false), threshold);
    }

    private static AlertEditorViewModel? Prefill(AlertEditorViewModel? editor, double? threshold)
    {
        if (editor is not null && threshold is { } t && AlertEvaluator.IsValidRate(t))
            editor.ThresholdText = RoundTripAmountFormatter.Format(t, UserCulture.Current);
        return editor;
    }
}
