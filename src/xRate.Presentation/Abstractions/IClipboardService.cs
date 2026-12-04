namespace xRate.Presentation.Abstractions;

/// <summary>Clipboard (implemented by the app).</summary>
public interface IClipboardService
{
    void SetText(string text);
}
