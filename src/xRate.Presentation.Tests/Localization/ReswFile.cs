using System.Xml.Linq;

namespace xRate.Presentation.Tests.Localization;

/// <summary>Une entrée <c>&lt;data&gt;</c> d'un .resw.</summary>
internal sealed record ReswEntry(string Key, string Value, string? Comment);

/// <summary>Lecture d'un .resw (XML) : clés, valeurs, commentaires.</summary>
internal sealed class ReswFile
{
    private ReswFile(string path, IReadOnlyList<ReswEntry> entries)
    {
        Path = path;
        Entries = entries;
        ByKey = entries.GroupBy(e => e.Key).ToDictionary(g => g.Key, g => g.First(), StringComparer.Ordinal);
    }

    public string Path { get; }

    /// <summary>Entrées dans l'ordre du fichier (doublons éventuels inclus).</summary>
    public IReadOnlyList<ReswEntry> Entries { get; }

    public IReadOnlyDictionary<string, ReswEntry> ByKey { get; }

    public IEnumerable<string> Keys => ByKey.Keys;

    public static ReswFile Load(string path)
    {
        var doc = XDocument.Load(path);
        var entries = doc.Root!.Elements("data")
            .Where(d => d.Attribute("type") is null && d.Attribute("mimetype") is null)
            .Select(d => new ReswEntry(
                (string?)d.Attribute("name") ?? string.Empty,
                (string?)d.Element("value") ?? string.Empty,
                (string?)d.Element("comment")))
            .ToList();
        return new ReswFile(path, entries);
    }

    public string? Find(string key) => ByKey.TryGetValue(key, out var e) ? e.Value : null;
}
