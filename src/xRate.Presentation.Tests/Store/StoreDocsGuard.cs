using xRate.Presentation.Tests.Localization;

namespace xRate.Presentation.Tests.Store;

/// <summary>
/// The Store documents (listings, screenshot sheets, claims) are not part of this repository: tests that read them
/// skip cleanly when the folder is absent (CI, contributors).
/// </summary>
internal static class StoreDocsGuard
{
    /// <summary>Skips the calling test when the Store documents folder does not exist.</summary>
    public static void RequireStoreDocs() =>
        Assert.SkipUnless(Directory.Exists(RepoPaths.StoreDocs), "Store documents are kept in a private companion repository");
}
