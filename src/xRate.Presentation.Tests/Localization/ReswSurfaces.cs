namespace xRate.Presentation.Tests.Localization;

/// <summary>Les deux jeux de resw contrôlés : application et extension.</summary>
internal static class ReswSurfaces
{
    public const string App = "app";
    public const string Ext = "ext";

    public static readonly string[] Names = [App, Ext];

    public static string PathOf(string surface, string tag) =>
        surface == App ? RepoPaths.AppResw(tag) : RepoPaths.ExtResw(tag);

    /// <summary>Charge le resw ; échoue clairement s'il manque pour une langue livrée.</summary>
    public static ReswFile Load(string surface, string tag)
    {
        var path = PathOf(surface, tag);
        Assert.True(File.Exists(path), $"Fichier manquant pour une langue livrée : {RepoPaths.Relative(path)}");
        return ReswFile.Load(path);
    }

    /// <summary>Surface x langue livrée.</summary>
    public static TheoryData<string, string> Matrix() => Build(DeliveredLanguages.All);

    /// <summary>Surface x langue livrée autre que l'anglais.</summary>
    public static TheoryData<string, string> TranslatedMatrix() => Build(DeliveredLanguages.Translated);

    private static TheoryData<string, string> Build(IEnumerable<string> tags)
    {
        var list = tags.ToList();
        var data = new TheoryData<string, string>();
        foreach (var surface in Names)
        {
            foreach (var tag in list)
            {
                data.Add(surface, tag);
            }
        }

        return data;
    }
}
