namespace xRate.Presentation.Tests.Store;

/// <summary>Section <c>## Name</c> of a listing: text (lines joined by <c>\n</c>, trimmed) and "- " list items.</summary>
internal sealed record StoreListingSection(string Name, string Text, IReadOnlyList<string> Items);

/// <summary>Store listing split into sections, in file order (duplicates kept, reported by the tests).</summary>
internal sealed record StoreListing(IReadOnlyList<StoreListingSection> Sections)
{
    /// <summary>First section of this name (exact case), or null.</summary>
    public StoreListingSection? Section(string name) =>
        Sections.FirstOrDefault(s => string.Equals(s.Name, name, StringComparison.Ordinal));
}

/// <summary>Screenshot caption "<c>01-main: text</c>".</summary>
internal sealed record StoreCaption(string SceneFile, string Text);
