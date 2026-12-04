namespace xRate.Presentation.Abstractions;

/// <summary>Screen reader announcements (Narrator), implemented by the app.</summary>
public interface IAnnouncer
{
    /// <summary>Announces <paramref name="message"/>; no effect when the text is empty.</summary>
    void Announce(string message);
}
