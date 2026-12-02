using System.Xml.Linq;
using xRate.Presentation.Text.Resources;

namespace xRate.Presentation.Tests.Text.Resources;

/// <summary>
/// <see cref="IStringSource"/> on a dictionary (built from a resw file or inline), recording the keys asked for and
/// the ones it did not have.
/// </summary>
public sealed class ReswStringSource(IReadOnlyDictionary<string, string> values, string languageTag) : IStringSource
{
    private readonly HashSet<string> _requested = new(StringComparer.Ordinal);
    private readonly HashSet<string> _missing = new(StringComparer.Ordinal);

    public string LanguageTag { get; } = languageTag;

    /// <summary>Keys asked for, found or not.</summary>
    public IReadOnlyCollection<string> Requested => _requested;

    /// <summary>Keys asked for but absent.</summary>
    public IReadOnlyCollection<string> Missing => _missing;

    public string? Find(string key)
    {
        _requested.Add(key);
        if (values.TryGetValue(key, out var value)) return value;
        _missing.Add(key);
        return null;
    }

    /// <summary>Source on the app resw of <paramref name="languageTag"/> (<c>src/xRate.App/Strings/{tag}/Resources.resw</c>).</summary>
    public static ReswStringSource FromAppResw(string languageTag) =>
        new(Load(Path.Combine(FindRepoRoot(), "src", "xRate.App", "Strings", languageTag, "Resources.resw")), languageTag);

    /// <summary>name → value of every <c>data</c> entry of a resw file.</summary>
    public static Dictionary<string, string> Load(string path)
    {
        var result = new Dictionary<string, string>(StringComparer.Ordinal);
        foreach (var data in XDocument.Load(path).Root!.Elements("data"))
        {
            string? name = (string?)data.Attribute("name");
            string? value = data.Element("value")?.Value;
            if (name is not null && value is not null) result[name] = value;
        }
        return result;
    }

    /// <summary>Folder of <c>xRate.slnx</c>, going up from the test binaries.</summary>
    public static string FindRepoRoot()
    {
        for (var dir = new DirectoryInfo(AppContext.BaseDirectory); dir is not null; dir = dir.Parent)
        {
            if (File.Exists(Path.Combine(dir.FullName, "xRate.slnx"))) return dir.FullName;
        }
        throw new DirectoryNotFoundException("xRate.slnx not found above " + AppContext.BaseDirectory);
    }
}
