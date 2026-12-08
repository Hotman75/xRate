using System.Globalization;
using System.Text.Json;
using xRate.Core.Board;
using xRate.Core.Charting;
using xRate.Core.Text;

namespace xRate.Core.Widgets;

/// <summary>
/// Data of the Windows widget cards (Adaptive Card templates of <see cref="WidgetTemplates"/>):
/// small = 1 pair, medium = 3 favorites, large = 5; footer "source · Rates from … · synced …";
/// actions <see cref="WidgetVerbs.Refresh"/> and <see cref="WidgetVerbs.Open"/> are in the templates, plus
/// <see cref="WidgetVerbs.Swap"/> and <see cref="WidgetVerbs.Next"/> on the small card (state of <see cref="WidgetCardInput.State"/>).
/// </summary>
public static class WidgetDataBuilder
{
    /// <summary>Longest value shown next to the sparkline on the small card; a longer one takes its place ("0,00005882").</summary>
    internal const int SmallSparklineMaxValueLength = 8;

    /// <summary>Maximum number of rows for <paramref name="size"/>: 1 / 3 / 5.</summary>
    public static int MaxRows(WidgetSize size) => size switch
    {
        WidgetSize.Small => 1,
        WidgetSize.Medium => 3,
        WidgetSize.Large => 5,
        _ => throw new ArgumentOutOfRangeException(nameof(size), size, null)
    };

    /// <summary>Widgets host name of <paramref name="size"/>: "small" / "medium" / "large".</summary>
    public static string HostName(WidgetSize size) => size switch
    {
        WidgetSize.Small => "small",
        WidgetSize.Medium => "medium",
        WidgetSize.Large => "large",
        _ => throw new ArgumentOutOfRangeException(nameof(size), size, null)
    };

    /// <summary>Card data; texts in English when <paramref name="texts"/> is null, times in local time.</summary>
    public static WidgetCardData Build(WidgetCardInput input, CultureInfo culture, ISyncTexts? texts = null)
        => Build(input, culture, texts ?? EnglishSyncTexts.Instance, TimeZoneInfo.Local);

    /// <summary>JSON of <see cref="Build(WidgetCardInput, CultureInfo, ISyncTexts?)"/> (data of WidgetUpdateRequestOptions).</summary>
    public static string BuildJson(WidgetCardInput input, CultureInfo culture, ISyncTexts? texts = null)
        => ToJson(Build(input, culture, texts));

    /// <summary>Serializes card data (source-generated, camelCase).</summary>
    public static string ToJson(WidgetCardData data)
    {
        ArgumentNullException.ThrowIfNull(data);
        return JsonSerializer.Serialize(data, WidgetJsonContext.Default.WidgetCardData);
    }

    internal static WidgetCardData Build(WidgetCardInput input, CultureInfo culture, ISyncTexts texts, TimeZoneInfo zone)
    {
        ArgumentNullException.ThrowIfNull(input);
        ArgumentNullException.ThrowIfNull(input.Quotes);
        ArgumentNullException.ThrowIfNull(culture);
        ArgumentNullException.ThrowIfNull(texts);
        ArgumentNullException.ThrowIfNull(zone);

        string baseCode = input.Source.Value;
        bool small = input.Size == WidgetSize.Small;
        // Only the small card follows the per-widget state (one pair); medium and large stay source → favorites.
        bool inverted = small && input.State.Inverted;
        var rows = new List<WidgetRowData>(MaxRows(input.Size));
        foreach (var quote in input.Quotes.Take(MaxRows(input.Size)))
            rows.Add(Row(baseCode, inverted ? WidgetQuoteInverter.Invert(quote) : quote, inverted, input, culture));

        string amount = WidgetNumberFormatter.Amount(input.Amount, culture);
        string baseLabel = $"{amount} {baseCode}";
        int favoriteCount = Math.Max(input.FavoriteCount ?? input.Quotes.Count, rows.Count);
        string pairLabel = rows.Count == 0
            ? string.Empty
            : inverted ? $"{amount} {rows[0].Code} → {baseCode}" : $"{baseLabel} → {rows[0].Code}";

        return new WidgetCardData(
            HostName(input.Size),
            baseCode,
            baseLabel,
            input.EqualsText,
            rows.Count > 0,
            input.EmptyText,
            rows,
            WidgetFooter.Full(input, culture, texts, zone),
            WidgetFooter.Short(input, culture, texts, zone))
        {
            RefreshText = input.RefreshText,
            PairLabel = pairLabel,
            CanSwap = small && rows.Count > 0,
            HasNext = small && favoriteCount > 1,
            SwapState = small ? input.State.Swapped().ToText() : string.Empty,
            NextState = small ? input.State.Next(favoriteCount).ToText() : string.Empty,
            SwapText = input.SwapText,
            NextText = input.NextText,
        };
    }

    private static WidgetRowData Row(string baseCode, FavoriteQuote quote, bool inverted, WidgetCardInput input, CultureInfo culture)
    {
        string code = quote.Currency.Code.Value;
        double? value = quote.Rate is { } rate ? rate * input.Amount : null;

        string change = string.Empty, trend = string.Empty, changeText = string.Empty, color = "Default";
        if (quote.ChangePercent7d is { } percent && double.IsFinite(percent))
        {
            var direction = TrendCalculator.DirectionOf(percent);
            change = WidgetNumberFormatter.Percent(percent, culture);
            trend = WidgetNumberFormatter.Trend(direction);
            string arrow = WidgetNumberFormatter.Arrow(direction);
            changeText = arrow.Length == 0 ? change : $"{arrow} {change}";
            color = WidgetNumberFormatter.Color(direction);
        }

        string valueText = WidgetNumberFormatter.Value(value, culture);
        bool hasSparkRoom = input.Size != WidgetSize.Small || valueText.Length <= SmallSparklineMaxValueLength;
        string spark = hasSparkRoom ? SparklineSvg.DataUriOf(quote.Sparkline, input.SparklineColor) : string.Empty;
        string sparkAlt = spark.Length == 0 ? string.Empty
            : inverted ? $"{code} {baseCode} 7 days" : $"{baseCode} {code} 7 days";

        // "open" opens the pair as shown: favorite → source when the small card is inverted.
        string openBase = inverted ? code : baseCode;
        string openQuote = inverted ? baseCode : code;
        return new WidgetRowData(
            code,
            quote.Currency.Name,
            openBase + openQuote,
            valueText,
            change,
            trend,
            changeText,
            color,
            spark,
            sparkAlt)
        {
            OpenBase = openBase,
            OpenQuote = openQuote,
        };
    }
}
