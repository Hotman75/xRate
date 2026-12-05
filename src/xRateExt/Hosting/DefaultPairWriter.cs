using System;
using System.Threading.Tasks;
using xRate.Core.Currencies;
using xRate.Core.Settings;
using xRate.Presentation.Palette.Settings;

namespace xRateExt.Hosting;

/// <summary>
/// Saves the default pair chosen in the extension settings form, so that the palette, the app and the old v1 files agree
/// (<see cref="DefaultPairSaveRules"/>): preferences.json first (source and first favorite, only when the file exists,
/// never created), then settings.json v1 (format unchanged, AtomicFile). Returns the toast text. Never throws.
/// </summary>
internal sealed class DefaultPairWriter
{
    private readonly PaletteHost _host;

    public DefaultPairWriter(PaletteHost host)
    {
        _host = host;
    }

    /// <summary>Saves <paramref name="from"/> → <paramref name="to"/>; returns the message to show.</summary>
    public async Task<string> SaveAsync(CurrencyCode from, CurrencyCode to)
    {
        SharedFavoriteEditResult? preferences = null;
        bool settingsSaved = false;
        try
        {
            if (_host.HasStoredPreferencesFile())
            {
                preferences = await _host.SharedFavorites.SetDefaultPairAsync(from.Value, to.Value).ConfigureAwait(false);
            }

            if (DefaultPairSaveRules.WritesSettings(preferences))
            {
                settingsSaved = await _host.SaveDefaultPairAsync(from, to).ConfigureAwait(false);
            }
        }
#pragma warning disable CA1031 // Any failure is reported to the user as "Couldn't save settings".
        catch (Exception ex)
#pragma warning restore CA1031
        {
            System.Diagnostics.Debug.WriteLine($"Default pair save failed: {ex.Message}");
        }

        ResolvedDefaultPair effective = _host.ResolveDefaultPair();
        return DefaultPairSaveRules.Message(preferences, settingsSaved, from, to, effective, _host.Texts);
    }
}
