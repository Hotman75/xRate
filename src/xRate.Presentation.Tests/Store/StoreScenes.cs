namespace xRate.Presentation.Tests.Store;

/// <summary>Scène de capture : numéro (01–11), identifiant, nom de fichier <c>NN-id.png</c>.</summary>
internal sealed record StoreScene(int Number, string Id, bool Required)
{
    /// <summary><c>01-main</c> : préfixe des légendes et nom de fichier sans extension.</summary>
    public string FileStem => $"{Number:00}-{Id}";

    public string FileName => FileStem + ".png";
}

/// <summary>
/// Identifiants de scène gelés au lot 0 (PHASE9 « Contrat gelé »). Les scènes <see cref="StoreScene.Required"/>
/// doivent exister dans chaque série livrée (<see cref="StoreLanguages.Screenshots"/>).
/// </summary>
internal static class StoreScenes
{
    public static readonly IReadOnlyList<StoreScene> App =
    [
        new(1, "main", Required: true),
        new(2, "chart", Required: true),
        new(3, "picker", Required: true),
        new(4, "compact", Required: true),
        new(5, "alerts", Required: true),
        new(6, "fees-date", Required: true),
        new(7, "widget", Required: false),
        new(8, "palette", Required: false),
        new(9, "settings", Required: false),
        new(10, "history", Required: false),
        new(11, "compare", Required: false),
    ];

    /// <summary>Scènes de l'extension (alias du plan : e1 à e6), toutes manuelles, donc facultatives.</summary>
    public static readonly IReadOnlyList<StoreScene> Ext =
    [
        new(1, "convert", Required: false),
        new(2, "favorites", Required: false),
        new(3, "mixed", Required: false),
        new(4, "catalog", Required: false),
        new(5, "actions", Required: false),
        new(6, "fallback", Required: false),
    ];

    public static IReadOnlyList<StoreScene> Of(StoreProduct product) => product == StoreProduct.App ? App : Ext;
}
