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
        var editor = BeginCreate(quote);
        if (editor is not null && threshold is { } t && AlertEvaluator.IsValidRate(t))
            editor.ThresholdText = RoundTripAmountFormatter.Format(t, UserCulture.Current);
        return editor;
    }
}
