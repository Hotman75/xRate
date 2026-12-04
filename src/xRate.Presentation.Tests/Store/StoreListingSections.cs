namespace xRate.Presentation.Tests.Store;

/// <summary>Fixed section titles, in English in all languages, in this order.</summary>
internal static class StoreListingSections
{
    public const string Title = "Title";
    public const string ShortDescription = "Short description";
    public const string Description = "Description";
    public const string Features = "Features";
    public const string Keywords = "Keywords";
    public const string WhatsNew = "What's new";
    public const string Copyright = "Copyright";
    public const string ScreenshotCaptions = "Screenshot captions";

    /// <summary>Expected order of the sections.</summary>
    public static readonly IReadOnlyList<string> Ordered =
        [Title, ShortDescription, Description, Features, Keywords, WhatsNew, Copyright, ScreenshotCaptions];

    /// <summary>Sections whose content is a "- " list (all the text must be list items).</summary>
    public static readonly IReadOnlySet<string> Lists = new HashSet<string>(StringComparer.Ordinal)
    {
        Features, Keywords, ScreenshotCaptions,
    };
}
