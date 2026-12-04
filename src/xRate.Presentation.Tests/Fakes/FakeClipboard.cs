using xRate.Presentation.Abstractions;

namespace xRate.Presentation.Tests.Fakes;

/// <summary>Test clipboard: remembers the copied texts.</summary>
internal sealed class FakeClipboard : IClipboardService
{
    public List<string> Texts { get; } = [];

    public string? LastText => Texts.Count == 0 ? null : Texts[^1];

    public void SetText(string text) => Texts.Add(text);
}
