using System.Collections.Concurrent;

namespace xRate.Core.Widgets;

/// <summary>
/// Adaptive Card 1.5 templates of the widget (embedded resources Widgets/Templates/*.json), bound to
/// <see cref="WidgetCardData"/>: <c>RatesSmall.json</c> for one pair, <c>RatesList.json</c> for medium and large.
/// </summary>
public static class WidgetTemplates
{
    private const string ResourcePrefix = "xRate.Core.Widgets.Templates.";
    private static readonly ConcurrentDictionary<string, string> Cache = new();

    /// <summary>Template JSON for <paramref name="size"/>.</summary>
    public static string Get(WidgetSize size) => Load(size switch
    {
        WidgetSize.Small => "RatesSmall.json",
        WidgetSize.Medium or WidgetSize.Large => "RatesList.json",
        _ => throw new ArgumentOutOfRangeException(nameof(size), size, null)
    });

    private static string Load(string fileName) => Cache.GetOrAdd(fileName, static name =>
    {
        using var stream = typeof(WidgetTemplates).Assembly.GetManifestResourceStream(ResourcePrefix + name)
            ?? throw new InvalidOperationException($"Missing widget template resource '{ResourcePrefix + name}'.");
        using var reader = new StreamReader(stream);
        return reader.ReadToEnd();
    });
}
