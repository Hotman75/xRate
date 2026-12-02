namespace xRate.Presentation.Tests.Localization;

/// <summary>Chemins du dépôt, trouvés en remontant du dossier de test jusqu'à <c>xRate.slnx</c>.</summary>
internal static class RepoPaths
{
    private static readonly Lazy<string> RootLazy = new(FindRoot);

    /// <summary>Racine du dépôt (dossier de <c>xRate.slnx</c>).</summary>
    public static string Root => RootLazy.Value;

    public static string AppProject => Path.Combine(Root, "src", "xRate.App");

    public static string ExtProject => Path.Combine(Root, "src", "xRateExt");

    /// <summary>Resw de l'application pour une langue (<c>en-US</c>, <c>fr-FR</c>…).</summary>
    public static string AppResw(string tag) => Path.Combine(AppProject, "Strings", tag, "Resources.resw");

    /// <summary>Resw de l'extension Command Palette pour une langue.</summary>
    public static string ExtResw(string tag) => Path.Combine(ExtProject, "Strings", tag, "Resources.resw");

    /// <summary>Manifestes pouvant consommer des <c>ms-resource:</c>.</summary>
    public static IEnumerable<string> Manifests()
    {
        yield return Path.Combine(AppProject, "Package.appxmanifest");
        yield return Path.Combine(ExtProject, "Package.appxmanifest");
    }

    /// <summary>Chemin relatif au dépôt, avec des « / » (messages d'échec lisibles).</summary>
    public static string Relative(string path) => Path.GetRelativePath(Root, path).Replace(Path.DirectorySeparatorChar, '/');

    /// <summary>Tous les .xaml de l'app, hors bin/obj et hors <c>Views/Legacy</c>.</summary>
    public static IReadOnlyList<string> AppXamlFiles(bool includeLegacy = false) =>
        Directory.EnumerateFiles(AppProject, "*.xaml", SearchOption.AllDirectories)
            .Where(f => !IsBuildOutput(f) && (includeLegacy || !IsLegacy(f)))
            .Order(StringComparer.Ordinal)
            .ToList();

    /// <summary>Fichiers C# (hors bin/obj et hors projets de test) d'un dossier de <c>src</c>.</summary>
    public static IEnumerable<string> SourceFiles(params string[] projectFolders) =>
        projectFolders
            .Select(p => Path.Combine(Root, "src", p))
            .Where(Directory.Exists)
            .SelectMany(p => Directory.EnumerateFiles(p, "*.cs", SearchOption.AllDirectories))
            .Where(f => !IsBuildOutput(f));

    private static bool IsBuildOutput(string path)
    {
        var parts = Path.GetRelativePath(Root, path).Split(Path.DirectorySeparatorChar, Path.AltDirectorySeparatorChar);
        return parts.Contains("bin") || parts.Contains("obj");
    }

    private static bool IsLegacy(string path) =>
        Relative(path).Contains("/Views/Legacy/", StringComparison.OrdinalIgnoreCase);

    private static string FindRoot()
    {
        var dir = new DirectoryInfo(AppContext.BaseDirectory);
        while (dir is not null)
        {
            if (File.Exists(Path.Combine(dir.FullName, "xRate.slnx")))
            {
                return dir.FullName;
            }

            dir = dir.Parent;
        }

        throw new InvalidOperationException("xRate.slnx introuvable en remontant depuis " + AppContext.BaseDirectory);
    }
}
