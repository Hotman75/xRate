namespace xRate.Presentation.Palette;

/// <summary>
/// Tag of a palette row: <paramref name="Text"/>, color intent <paramref name="Tone"/> and optional
/// <paramref name="ToolTip"/>. A string converts to a neutral tag, so composers that build plain text tags keep working.
/// </summary>
public sealed record PaletteTag(string Text, PaletteTagTone Tone = PaletteTagTone.Neutral, string? ToolTip = null)
{
    /// <summary>Neutral tag of <paramref name="text"/>.</summary>
    public static implicit operator PaletteTag(string text) => new(text ?? string.Empty);

    /// <summary>Neutral tags of <paramref name="texts"/>, in order.</summary>
    public static IReadOnlyList<PaletteTag> From(IReadOnlyList<string> texts)
    {
        ArgumentNullException.ThrowIfNull(texts);
        if (texts.Count == 0) return [];
        var tags = new PaletteTag[texts.Count];
        for (int i = 0; i < texts.Count; i++) tags[i] = texts[i];
        return tags;
    }

    /// <summary>Text of the tag (lets a tag read like the text it carries in messages and logs).</summary>
    public override string ToString() => Text;
}
