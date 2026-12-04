using System.Text.Json;

namespace xRate.Core.Tests.Widgets;

/// <summary>Recursive walk of a JSON document (Adaptive Card templates).</summary>
internal static class JsonWalker
{
    /// <summary>Values of all properties named <paramref name="property"/>, at any depth.</summary>
    public static IEnumerable<JsonElement> Find(JsonElement element, string property)
    {
        switch (element.ValueKind)
        {
            case JsonValueKind.Object:
                foreach (var p in element.EnumerateObject())
                {
                    if (p.Name == property) yield return p.Value;
                    foreach (var e in Find(p.Value, property)) yield return e;
                }
                break;
            case JsonValueKind.Array:
                foreach (var item in element.EnumerateArray())
                    foreach (var e in Find(item, property)) yield return e;
                break;
        }
    }

    /// <summary>All the strings of the document.</summary>
    public static IEnumerable<string> Strings(JsonElement element)
    {
        switch (element.ValueKind)
        {
            case JsonValueKind.String:
                yield return element.GetString()!;
                break;
            case JsonValueKind.Object:
                foreach (var p in element.EnumerateObject())
                    foreach (var s in Strings(p.Value)) yield return s;
                break;
            case JsonValueKind.Array:
                foreach (var item in element.EnumerateArray())
                    foreach (var s in Strings(item)) yield return s;
                break;
        }
    }
}
