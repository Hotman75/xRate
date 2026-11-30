namespace xRate.Presentation.Abstractions;

/// <summary>Presse-papiers (implémenté côté app).</summary>
public interface IClipboardService
{
    void SetText(string text);
}
