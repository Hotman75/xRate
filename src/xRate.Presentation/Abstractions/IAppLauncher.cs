using xRate.Presentation.Launch;

namespace xRate.Presentation.Abstractions;

/// <summary>Opens the xRate main window from a headless process (widget provider), implemented by the app.</summary>
public interface IAppLauncher
{
    /// <summary>Opens xRate on <paramref name="request"/> (pair when <see cref="ActivationRequest.HasPair"/>); never throws.</summary>
    Task OpenAsync(ActivationRequest request);
}
