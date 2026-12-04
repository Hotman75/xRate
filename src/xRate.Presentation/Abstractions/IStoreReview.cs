namespace xRate.Presentation.Abstractions;

/// <summary>Rating prompt in the Microsoft Store.</summary>
public interface IStoreReview
{
    /// <summary>Opens the rating prompt; true if it could be shown.</summary>
    Task<bool> RequestAsync();
}
