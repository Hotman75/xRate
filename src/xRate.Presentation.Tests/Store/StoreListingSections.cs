namespace xRate.Presentation.Tests.Store;

/// <summary>Titres de section fixes, en anglais dans toutes les langues, dans cet ordre (PHASE9 §2.1).</summary>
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

    /// <summary>Ordre attendu des sections.</summary>
    public static readonly IReadOnlyList<string> Ordered =
        [Title, ShortDescription, Description, Features, Keywords, WhatsNew, Copyright, ScreenshotCaptions];

    /// <summary>Sections dont le contenu est une liste « - » (tout le texte doit être en éléments de liste).</summary>
    public static readonly IReadOnlySet<string> Lists = new HashSet<string>(StringComparer.Ordinal)
    {
        Features, Keywords, ScreenshotCaptions,
    };
}
