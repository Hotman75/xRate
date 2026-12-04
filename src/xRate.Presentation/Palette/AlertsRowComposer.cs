using xRate.Core.Alerts;
using xRate.Core.Currencies;
using xRate.Presentation.Formatting;

namespace xRate.Presentation.Palette;

/// <summary>
/// Rows of the rate alerts page (Lot E, E7), read only: the alerts of the app (alerts.json), in their order, then
/// "Create an alert in xRate". Same summary and status as the app alerts list. Pure, no I/O.
/// </summary>
/// <remarks>
/// Row: title "EUR/USD above 1.1000", subtitle "Current rate: 1.0968" (shared cache; absent when unknown), status tag
/// "active", "off" or "reached on 03/12/2026 14:32" (one-shot alert turned off by its trigger); Enter opens the pair in
/// xRate. No alert: "No alerts yet". Alerts with an unreadable currency code are skipped.
/// </remarks>
public static class AlertsRowComposer
{
    /// <summary>
    /// Rows of <paramref name="alerts"/>. <paramref name="currentRate"/>: rate of a pair from the cache (null: unknown);
    /// <paramref name="toLocal"/>: UTC → local time (tests).
    /// </summary>
    public static IReadOnlyList<PaletteRow> Build(
        IReadOnlyList<RateAlert> alerts, PaletteContext context, PaletteRateLookup currentRate, Func<DateTime, DateTime>? toLocal = null)
    {
        ArgumentNullException.ThrowIfNull(alerts);
        ArgumentNullException.ThrowIfNull(context);
        ArgumentNullException.ThrowIfNull(currentRate);
        toLocal ??= utc => DateTime.SpecifyKind(utc, DateTimeKind.Utc).ToLocalTime();
        IPaletteTexts texts = context.Texts;

        var rows = new List<PaletteRow>(alerts.Count + 1);
        foreach (RateAlert alert in alerts)
        {
            if (!CurrencyCode.TryParse(alert.Base, out var @base) || !CurrencyCode.TryParse(alert.Quote, out var quote)) continue;

            double? rate = currentRate(@base.Value, quote.Value);
            string subtitle = rate is { } r && double.IsFinite(r) && r > 0
                ? texts.AlertCurrentRate(AmountFormatter.FormatRate(r, context.Culture))
                : string.Empty;

            rows.Add(new PaletteRow(
                PaletteRowKind.Alert,
                SummaryOf(alert, @base, quote, context),
                subtitle,
                @base,
                PaletteActions.OpenPair(texts, @base, quote) ?? PaletteActions.None,
                [PaletteActions.LaunchApp(texts)],
                [StatusOf(alert, context, toLocal)]));
        }

        if (rows.Count == 0)
        {
            rows.Add(new PaletteRow(PaletteRowKind.Info, texts.NoAlerts, string.Empty, null, PaletteActions.None, [], []));
        }

        rows.Add(new PaletteRow(
            PaletteRowKind.Link, texts.CreateAlertInXRate, string.Empty, null,
            new PaletteAction(PaletteActionKind.LaunchApp, texts.CreateAlertInXRate), [], []));
        return rows;
    }

    /// <summary>"EUR/USD above 1.1000" (pair as in the app notifications, threshold with the rate decimals).</summary>
    internal static string SummaryOf(RateAlert alert, CurrencyCode @base, CurrencyCode quote, PaletteContext context)
    {
        string pair = $"{@base.Value}/{quote.Value}";
        string threshold = AmountFormatter.FormatRate(alert.Threshold, context.Culture);
        return alert.Direction == AlertDirection.Below
            ? context.Texts.AlertBelow(pair, threshold)
            : context.Texts.AlertAbove(pair, threshold);
    }

    /// <summary>Active when enabled; "reached on …" (local time) for a one-shot alert turned off by its trigger; off otherwise.</summary>
    internal static string StatusOf(RateAlert alert, PaletteContext context, Func<DateTime, DateTime> toLocal)
    {
        if (alert.IsEnabled) return context.Texts.AlertActive;
        if (!alert.Rearm && alert.LastTriggeredUtc is { } reached)
            return context.Texts.AlertReachedOn(toLocal(reached).ToString("g", context.Culture));
        return context.Texts.AlertOff;
    }
}
