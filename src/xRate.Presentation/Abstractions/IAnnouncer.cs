namespace xRate.Presentation.Abstractions;

/// <summary>Annonces au lecteur d'écran (Narrateur), implémentées côté app.</summary>
public interface IAnnouncer
{
    /// <summary>Annonce <paramref name="message"/> ; sans effet si le texte est vide.</summary>
    void Announce(string message);
}
