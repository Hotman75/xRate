using System;
using System.Diagnostics;
using System.Threading.Tasks;
using Windows.ApplicationModel;
using Windows.Services.Store;
using Windows.System;
using xRate.Presentation.Abstractions;

namespace xRate.App.Services;

/// <summary>
/// <see cref="IStoreReview"/>: Store rating dialog (StoreContext.RequestRateAndReviewAppAsync, attached to the
/// provided window); on error, falls back to the Store review page (ms-windows-store://review/?PFN=…).
/// A cancellation by the user returns false without fallback. Call on the UI thread.
/// Note: the rating dialog only really works for an app installed from the Store.
/// </summary>
public sealed class StoreReviewService : IStoreReview
{
    private readonly Func<nint> _windowHandle;

    /// <param name="windowHandle">HWND of the owner window (read when the request is made).</param>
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
            // Package.Current throws when unpackaged; LaunchUriAsync can fail without the Store.
            Debug.WriteLine($"StoreReviewService: review page fallback failed: {ex.Message}");
            return false;
        }
    }
}
