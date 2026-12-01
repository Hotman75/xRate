using System;
using System.Diagnostics;
using System.Threading.Tasks;
using Windows.ApplicationModel;
using Windows.Services.Store;
using Windows.System;
using xRate.Presentation.Abstractions;

namespace xRate.App.Services;

/// <summary>
/// <see cref="IStoreReview"/> : boîte de notation du Store (StoreContext.RequestRateAndReviewAppAsync, rattachée à la
/// fenêtre fournie) ; en cas d'erreur, repli sur la page d'avis du Store (ms-windows-store://review/?PFN=…).
/// Une annulation par l'utilisateur renvoie false sans repli. À appeler sur le thread UI.
/// Note : la boîte de notation ne fonctionne réellement que pour une app installée depuis le Store.
/// </summary>
public sealed class StoreReviewService : IStoreReview
{
    private readonly Func<nint> _windowHandle;

    /// <param name="windowHandle">HWND de la fenêtre propriétaire (lu au moment de la demande).</param>
    public StoreReviewService(Func<nint> windowHandle)
    {
        _windowHandle = windowHandle ?? throw new ArgumentNullException(nameof(windowHandle));
    }

    public async Task<bool> RequestAsync()
    {
        try
        {
            var context = StoreContext.GetDefault();
            nint hwnd = _windowHandle();
            if (hwnd != 0) WinRT.Interop.InitializeWithWindow.Initialize(context, hwnd);

            var result = await context.RequestRateAndReviewAppAsync();
            switch (result.Status)
            {
                case StoreRateAndReviewStatus.Succeeded:
                    return true;
                case StoreRateAndReviewStatus.CanceledByUser:
                    return false;
                default:
                    Debug.WriteLine($"StoreReviewService: {result.Status} ({result.ExtendedError?.Message})");
                    break;
            }
        }
        catch (Exception ex)
        {
            Debug.WriteLine($"StoreReviewService: RequestRateAndReviewAppAsync failed: {ex.Message}");
        }

        return await OpenReviewPageAsync();
    }

    private static async Task<bool> OpenReviewPageAsync()
    {
        try
        {
            string familyName = Package.Current.Id.FamilyName;
            var uri = new Uri("ms-windows-store://review/?PFN=" + Uri.EscapeDataString(familyName));
            return await Launcher.LaunchUriAsync(uri);
        }
        catch (Exception ex)
        {
            // Package.Current lève hors empaquetage ; LaunchUriAsync peut échouer sans Store.
            Debug.WriteLine($"StoreReviewService: review page fallback failed: {ex.Message}");
            return false;
        }
    }
}
