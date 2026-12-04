using System.Xml.Linq;
using System.Text.RegularExpressions;
using xRate.Presentation.Tests.Localization;

namespace xRate.Presentation.Tests.Packaging;

/// <summary>Lecture (System.Xml.Linq) des manifestes MSIX et des csproj des deux paquets.</summary>
internal static class PackageManifestReader
{
    private static readonly XNamespace Foundation = "http://schemas.microsoft.com/appx/manifest/foundation/windows10";
    private static readonly XNamespace Phone = "http://schemas.microsoft.com/appx/2014/phone/manifest";
    private static readonly XNamespace Uap = "http://schemas.microsoft.com/appx/manifest/uap/windows10";
    private static readonly XNamespace Uap3 = "http://schemas.microsoft.com/appx/manifest/uap/windows10/3";
    private static readonly XNamespace Com = "http://schemas.microsoft.com/appx/manifest/com/windows10";
    private static readonly XNamespace Desktop = "http://schemas.microsoft.com/appx/manifest/desktop/windows10";

    /// <summary>Phase 11 : extensions <c>desktop:Extension</c> de catégorie <paramref name="category"/>.</summary>
    public static IReadOnlyList<XElement> DesktopExtensions(string package, string category) =>
        Root(package).Descendants(Desktop + "Extension")
            .Where(e => (string?)e.Attribute("Category") == category).ToList();

    /// <summary>Phase 11 : éléments <c>desktop:StartupTask</c> déclarés.</summary>
    public static IReadOnlyList<XElement> StartupTasks(string package) =>
        Root(package).Descendants(Desktop + "StartupTask").ToList();


    public static string ManifestPath(string package) => package == "app" ? RepoPaths.AppManifest : RepoPaths.ExtManifest;

    public static string CsprojPath(string package) => package == "app" ? RepoPaths.AppCsproj : RepoPaths.ExtCsproj;

    public static XDocument Manifest(string package) => XDocument.Load(ManifestPath(package));

    private static XElement Root(string package) => Manifest(package).Root!;

    private static XElement Identity(string package) => Root(package).Element(Foundation + "Identity")!;

    public static string IdentityName(string package) => (string)Identity(package).Attribute("Name")!;

    public static string IdentityPublisher(string package) => (string)Identity(package).Attribute("Publisher")!;

    public static string ManifestVersion(string package) => (string)Identity(package).Attribute("Version")!;

    /// <summary>Version <c>AppxPackageVersion</c> du csproj.</summary>
    public static string CsprojVersion(string package) =>
        (string)XDocument.Load(CsprojPath(package)).Descendants("AppxPackageVersion").Single();

    /// <summary><c>PhoneProductId</c> du manifeste, ou null s'il n'y a pas de <c>mp:PhoneIdentity</c>.</summary>
    public static string? PhoneProductId(string package) =>
        (string?)Root(package).Element(Phone + "PhoneIdentity")?.Attribute("PhoneProductId");

    public static string PackageDisplayName(string package) =>
        (string)Root(package).Element(Foundation + "Properties")!.Element(Foundation + "DisplayName")!;

    /// <summary>CLSID des classes COM déclarées (<c>com:Class</c>), en minuscules.</summary>
    public static IReadOnlyList<string> ComClassIds(string package) =>
        Root(package).Descendants(Com + "Class").Select(c => ((string)c.Attribute("Id")!).ToLowerInvariant()).ToList();

    /// <summary>Noms de protocole déclarés (<c>uap:Protocol</c>).</summary>
    public static IReadOnlyList<string> Protocols(string package) =>
        Root(package).Descendants(Uap + "Protocol").Select(p => (string)p.Attribute("Name")!).ToList();

    /// <summary>Couples (Name, Id) des <c>uap3:AppExtension</c>.</summary>
    public static IReadOnlyList<(string Name, string Id)> AppExtensions(string package) =>
        Root(package).Descendants(Uap3 + "AppExtension")
            .Select(e => ((string)e.Attribute("Name")!, (string)e.Attribute("Id")!)).ToList();

    public static bool IsFourPartVersion(string version) => Regex.IsMatch(version, @"^\d+\.\d+\.\d+\.\d+$");
}
