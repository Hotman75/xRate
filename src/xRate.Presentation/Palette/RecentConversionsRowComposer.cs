using xRate.Core.Conversions;
using xRate.Core.Currencies;
using xRate.Presentation.Conversions;

namespace xRate.Presentation.Palette;

/// <summary>
/// Rows of the recent conversions page, read only: the conversions recorded by the app
/// (conversions.json), newest first, one section per local day. Pure, no I/O.
/// </summary>
/// <remarks>
/// Row: title "91.17 EUR", subtitle "100.00 USD · 14:32", tags "incl. 2.5% fee" and "rate of Mar 1, 2024" when they
/// apply; Enter copies the result; menu: Copy with code, Copy raw value, Open in xRate. No conversion: "No
/// conversions yet". Records with an unreadable currency code are skipped.
/// </remarks>
public static class RecentConversionsRowComposer
{
    /// <summary>Rows of <paramref name="records"/> (any order; shown newest first). <paramref name="toLocal"/>: UTC → local time (tests).</summary>
    public static IReadOnlyList<PaletteRow> Build(
        IReadOnlyList<ConversionRecord> records, PaletteContext context, Func<DateTimeOffset, DateTime>? toLocal = null)
    {
        ArgumentNullException.ThrowIfNull(records);
        ArgumentNullException.ThrowIfNull(context);
        toLocal ??= at => at.ToLocalTime().DateTime;
        IPaletteTexts texts = context.Texts;

        var rows = new List<PaletteRow>(records.Count);
        foreach (ConversionRecord record in records.OrderByDescending(r => r.AtUtc))
        {
            if (!CurrencyCode.TryParse(record.From, out var from) || !CurrencyCode.TryParse(record.To, out var to)) continue;
            if (!double.IsFinite(record.Amount) || !double.IsFinite(record.Result)) continue;

            DateTime local = toLocal(record.AtUtc);
            string section = ConversionDateFormatter.ShortDate(DateOnly.FromDateTime(local), context.Culture);
            string subtitle = $"{PaletteFormat.Money(record.Amount, from, context.Culture)}{context.Texts.Sync.Separator}{local.ToString("t", context.Culture)}";

            var tags = new List<string>(2);
            if (record.FeePercent is { } fee && double.IsFinite(fee) && fee != 0)
                tags.Add(texts.TagFee(PaletteAdjustments.FormatPercent(fee, context.Culture)));
            if (record.AsOf is { } asOf)
                tags.Add(texts.TagRateOf(ConversionDateFormatter.LongDate(asOf, context.Culture)));

            var more = new List<PaletteAction>(3)
            {
                PaletteActions.Copy(texts.CopyWithCode, PaletteCopyTexts.ResultWithCode(record.Result, to, context.Culture)),
                PaletteActions.Copy(texts.CopyRawValue, PaletteCopyTexts.Raw(record.Result, PaletteCopyTexts.AmountDecimals)),
            };
            PaletteActions.AddIf(more, PaletteActions.OpenPair(texts, from, to));

            rows.Add(new PaletteRow(
                PaletteRowKind.Conversion,
                PaletteFormat.Money(record.Result, to, context.Culture),
                subtitle,
                to,
                PaletteActions.Copy(texts.CopyResult, PaletteCopyTexts.Result(record.Result, context.Culture)),
                more,
                PaletteTag.From(tags),
                Section: section));
        }

        if (rows.Count == 0)
        {
            rows.Add(new PaletteRow(PaletteRowKind.Info, texts.NoConversionsYet, string.Empty, null, PaletteActions.None, [], []));
        }
        return rows;
    }
}
