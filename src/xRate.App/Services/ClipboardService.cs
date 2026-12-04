using xRate.App.Helpers;
using xRate.Presentation.Abstractions;

namespace xRate.App.Services;

/// <summary><see cref="IClipboardService"/> délégué à <see cref="ClipboardHelper"/> (même comportement qu'en v1.1).</summary>
public sealed class ClipboardService : IClipboardService
{
    public void SetText(string text) => ClipboardHelper.Copy(text);
}
