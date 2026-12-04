namespace xRate.Presentation.Tests.Store;

/// <summary>Section <c>## Nom</c> d'une fiche : texte (lignes jointes par <c>\n</c>, rogné) et éléments de liste « - ».</summary>
internal sealed record StoreListingSection(string Name, string Text, IReadOnlyList<string> Items);

/// <summary>Fiche Store découpée en sections, dans l'ordre du fichier (doublons conservés, signalés par les tests).</summary>
internal sealed record StoreListing(IReadOnlyList<StoreListingSection> Sections)
{
    /// <summary>Première section de ce nom (casse exacte), ou null.</summary>
    public StoreListingSection? Section(string name) =>
        Sections.FirstOrDefault(s => string.Equals(s.Name, name, StringComparison.Ordinal));
}

/// <summary>Légende de capture « <c>01-main: texte</c> ».</summary>
internal sealed record StoreCaption(string SceneFile, string Text);
