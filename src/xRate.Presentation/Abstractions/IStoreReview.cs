namespace xRate.Presentation.Abstractions;

/// <summary>Demande de note dans le Microsoft Store.</summary>
public interface IStoreReview
{
    /// <summary>Ouvre la demande de note ; true si elle a pu être affichée.</summary>
    Task<bool> RequestAsync();
}
