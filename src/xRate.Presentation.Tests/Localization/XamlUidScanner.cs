using System.Xml.Linq;

namespace xRate.Presentation.Tests.Localization;

/// <summary>Un élément XAML relevé : fichier, ligne, x:Uid éventuel et attributs sans espace de noms.</summary>
internal sealed record XamlElement(
    string File,
    int Line,
    string ElementName,
    string? Uid,
    IReadOnlyDictionary<string, string> Attributes)
{
    public string Location => $"{File}:{Line}";
}

/// <summary>Relevé des x:Uid et des attributs de texte d'un .xaml.</summary>
internal static class XamlUidScanner
{
    private static readonly XNamespace X = "http://schemas.microsoft.com/winfx/2006/xaml";

    /// <summary>Attributs portant du texte visible ou annoncé.</summary>
    public static readonly IReadOnlySet<string> TextAttributes = new HashSet<string>(StringComparer.Ordinal)
    {
        "Text", "Content", "Header", "PlaceholderText", "ToolTipService.ToolTip",
        "AutomationProperties.Name", "AutomationProperties.HelpText", "Title", "Label",
        "OnContent", "OffContent", "Description", "CloseButtonText", "PrimaryButtonText", "SecondaryButtonText",
    };

    /// <summary>Tous les éléments d'un fichier, avec leurs attributs (hors xmlns, x:…).</summary>
    public static IReadOnlyList<XamlElement> ScanElements(string path)
    {
        var doc = XDocument.Load(path, LoadOptions.SetLineInfo);
        var file = RepoPaths.Relative(path);
        var result = new List<XamlElement>();
        foreach (var el in doc.Descendants())
        {
            var attrs = el.Attributes()
                .Where(a => a.Name.NamespaceName.Length == 0)
                .ToDictionary(a => a.Name.LocalName, a => a.Value, StringComparer.Ordinal);
            System.Xml.IXmlLineInfo info = el;
            var line = info.HasLineInfo() ? info.LineNumber : 0;
            result.Add(new XamlElement(file, line, el.Name.LocalName, (string?)el.Attribute(X + "Uid"), attrs));
        }

        return result;
    }

    /// <summary>Éléments portant un x:Uid.</summary>
    public static IEnumerable<XamlElement> ScanUids(string path) => ScanElements(path).Where(e => e.Uid is not null);

    /// <summary>Attributs de texte d'un élément, avec leur valeur littérale.</summary>
    public static IEnumerable<KeyValuePair<string, string>> TextAttributesOf(XamlElement element) =>
        element.Attributes.Where(a => TextAttributes.Contains(a.Key));
}
