using System.Globalization;
using System.Text.Json;
using xRate.Core.Board;
using xRate.Core.Charting;
using xRate.Core.Text;

namespace xRate.Core.Widgets;

/// <summary>
/// Data of the Windows widget cards (Adaptive Card templates of <see cref="WidgetTemplates"/>):
/// small = 1 pair, medium = 3 favorites, large = 5; footer "source · Rates from … · synced …";
/// actions <see cref="WidgetVerbs.Refresh"/> and <see cref="WidgetVerbs.Open"/> are in the templates.
/// </summary>
public static class WidgetDataBuilder
{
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
        var rows = new List<WidgetRowData>(MaxRows(input.Size));
        foreach (var quote in input.Quotes.Take(MaxRows(input.Size)))
            rows.Add(Row(baseCode, quote, input, culture));

        return new WidgetCardData(
            HostName(input.Size),
            baseCode,
            $"{WidgetNumberFormatter.Amount(input.Amount, culture)} {baseCode}",
            input.EqualsText,
            rows.Count > 0,
            input.EmptyText,
            rows,
            WidgetFooter.Full(input, culture, texts, zone),
            WidgetFooter.Short(input, culture, texts, zone))
        {
            RefreshText = input.RefreshText
        };
    }

    private static WidgetRowData Row(string baseCode, FavoriteQuote quote, WidgetCardInput input, CultureInfo culture)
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

        string spark = SparklineSvg.DataUriOf(quote.Sparkline, input.SparklineColor);
        string sparkAlt = spark.Length == 0 ? string.Empty : $"{baseCode} {code} 7 days";

        return new WidgetRowData(
            code,
            quote.Currency.Name,
            baseCode + code,
            WidgetNumberFormatter.Value(value, culture),
            change,
            trend,
            changeText,
            color,
            spark,
            sparkAlt);
    }
}
