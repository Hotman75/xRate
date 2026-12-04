namespace xRate.Presentation.Tests.Store;

/// <summary>
/// Single source of the Store listing limits. Counted in <see cref="string.Length"/>.
/// </summary>
/// <remarks>
/// Confirmed (2026-12-02) on learn.microsoft.com ("add-and-edit-store-listing-info": description, short description,
/// features, What's new; "screenshots-and-images": screenshots, captions). Keywords and copyright are not
/// documented online: cautious values (Partner Center accepts 7 terms of 40 characters, 21 words; we keep 30).
/// The "project rules" are stricter than Partner Center, by editorial choice (readability, ja/zh/de overflow).
/// </remarks>
internal static class StoreListingLimits
{
    /// <summary>Short description: Partner Center limit (confirmed).</summary>
    public const int ShortDescriptionMax = 1_000;

    /// <summary>Short description: project rule (visible without "More").</summary>
    public const int ShortDescriptionProjectMax = 270;

    /// <summary>Description (confirmed).</summary>
    public const int DescriptionMax = 10_000;

    /// <summary>Number of features (confirmed).</summary>
    public const int FeatureCountMax = 20;

    /// <summary>Length of a feature (confirmed).</summary>
    public const int FeatureLengthMax = 200;

    /// <summary>Number of keywords ("search terms", undocumented: cautious value).</summary>
    public const int KeywordCountMax = 7;

    /// <summary>Length of a keyword (undocumented: cautious, Partner Center accepts 40).</summary>
    public const int KeywordLengthMax = 30;

    /// <summary>Distinct words across all keywords (undocumented).</summary>
    public const int KeywordDistinctWordsMax = 21;

    /// <summary>"What's new" (confirmed).</summary>
    public const int WhatsNewMax = 1_500;

    /// <summary>Copyright (undocumented: cautious value).</summary>
    public const int CopyrightMax = 200;

    /// <summary>Screenshot caption: Partner Center limit (confirmed).</summary>
    public const int CaptionMax = 200;

    /// <summary>Screenshot caption: project rule (sheet title, ja/zh/de overflow).</summary>
    public const int CaptionProjectMax = 60;

    /// <summary>Size of a PNG screenshot (confirmed).</summary>
    public const long ScreenshotMaxBytes = 50L * 1024 * 1024;

    /// <summary>Minimum dimensions of a desktop screenshot (confirmed).</summary>
    public const int ScreenshotMinWidth = 1366;

    /// <inheritdoc cref="ScreenshotMinWidth"/>
    public const int ScreenshotMinHeight = 768;

    /// <summary>Maximum dimensions of a desktop screenshot (confirmed).</summary>
    public const int ScreenshotMaxWidth = 3840;

    /// <inheritdoc cref="ScreenshotMaxWidth"/>
    public const int ScreenshotMaxHeight = 2160;

    /// <summary>Number of screenshots per listing and per language (confirmed).</summary>
    public const int ScreenshotCountMin = 1;

    /// <inheritdoc cref="ScreenshotCountMin"/>
    public const int ScreenshotCountMax = 10;
}
