namespace xRate.Presentation.Tests.Localization;

/// <summary>Repository paths, found by walking up from the test folder to <c>xRate.slnx</c>.</summary>
internal static class RepoPaths
{
    private static readonly Lazy<string> RootLazy = new(FindRoot);

    /// <summary>Repository root (folder of <c>xRate.slnx</c>).</summary>
    public static string Root => RootLazy.Value;

    public static string AppProject => Path.Combine(Root, "src", "xRate.App");

    public static string ExtProject => Path.Combine(Root, "src", "xRateExt");

    /// <summary>App resw for a language (<c>en-US</c>, <c>fr-FR</c>...).</summary>
    public static string AppResw(string tag) => Path.Combine(AppProject, "Strings", tag, "Resources.resw");

    /// <summary>Command Palette extension resw for a language.</summary>
    public static string ExtResw(string tag) => Path.Combine(ExtProject, "Strings", tag, "Resources.resw");

    /// <summary>Manifests that may consume <c>ms-resource:</c>.</summary>
    public static IEnumerable<string> Manifests()
    {
        yield return Path.Combine(AppProject, "Package.appxmanifest");
        yield return Path.Combine(ExtProject, "Package.appxmanifest");
    }

    /// <summary>MSIX manifest of the application.</summary>
    public static string AppManifest => Path.Combine(AppProject, "Package.appxmanifest");

    /// <summary>MSIX manifest of the Command Palette extension.</summary>
    public static string ExtManifest => Path.Combine(ExtProject, "Package.appxmanifest");

    /// <summary>Application project.</summary>
    public static string AppCsproj => Path.Combine(AppProject, "xRate.App.csproj");

    /// <summary>Extension project.</summary>
    public static string ExtCsproj => Path.Combine(ExtProject, "xRateExt.csproj");

    /// <summary>Store documents folder (absent on CI and for contributors).</summary>
    public static string StoreDocs => Path.Combine(Root, "internal", "docs", "store");

    /// <summary>Claims and proofs (<c>CLAIMS.md</c>).</summary>
    public static string StoreClaims => Path.Combine(StoreDocs, "CLAIMS.md");

    /// <summary>Folder of a product's listings (<c>listings/app</c> or <c>ext</c>).</summary>
    public static string StoreListingsDir(string productFolder) => Path.Combine(StoreDocs, "listings", productFolder);

    /// <summary>Listing of a product in a language (<c>listings/app/en-US.md</c>).</summary>
    public static string StoreListing(string productFolder, string tag) => Path.Combine(StoreListingsDir(productFolder), tag + ".md");

    /// <summary>Folder of a product's screenshot sheets (<c>screenshots/app</c> or <c>ext</c>).</summary>
    public static string StoreScreenshotsDir(string productFolder) => Path.Combine(StoreDocs, "screenshots", productFolder);

    /// <summary>Screenshot sheets of a product in a language (<c>screenshots/app/en-US</c>).</summary>
    public static string StoreScreenshots(string productFolder, string tag) => Path.Combine(StoreScreenshotsDir(productFolder), tag);

    /// <summary>Path relative to the repository, with "/" (readable failure messages).</summary>
    public static string Relative(string path) => Path.GetRelativePath(Root, path).Replace(Path.DirectorySeparatorChar, '/');

    /// <summary>All the app's .xaml files, excluding bin/obj and <c>Views/Legacy</c>.</summary>
    public static IReadOnlyList<string> AppXamlFiles(bool includeLegacy = false) =>
        Directory.EnumerateFiles(AppProject, "*.xaml", SearchOption.AllDirectories)
            .Where(f => !IsBuildOutput(f) && (includeLegacy || !IsLegacy(f)))
            .Order(StringComparer.Ordinal)
            .ToList();

    /// <summary>C# files (excluding bin/obj and test projects) of a <c>src</c> folder.</summary>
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

        throw new InvalidOperationException("xRate.slnx not found walking up from " + AppContext.BaseDirectory);
    }
}
