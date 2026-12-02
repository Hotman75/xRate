using System;
using System.Linq;
using xRate.Core.Rates.Adjustments;
using xRate.Core.Settings;

namespace xRateExt.Hosting;

/// <summary>
/// Fee and custom rates of preferences.json (phase 7b §2.1), read only: the extension never writes them.
/// <see cref="Read"/> goes through <see cref="IPreferencesService.ReadLatest"/> (file date checked, parsed again only
/// when it changed); <see cref="Changed"/> is raised when an external write (the app) changes the adjustment itself,
/// not on every write of preferences.json. Thread-safe.
/// </summary>
internal sealed class PreferencesRateAdjustment
{
    private readonly IPreferencesService _preferences;
    private readonly object _gate = new();
    private AppPreferences? _source; // preferences _current was computed from; guarded by _gate
    private RateAdjustment _current = RateAdjustment.None; // guarded by _gate
    private EventHandler? _changed;
    private bool _hooked;

    public PreferencesRateAdjustment(IPreferencesService preferences)
    {
        ArgumentNullException.ThrowIfNull(preferences);
        _preferences = preferences;
    }

    /// <summary>
    /// The adjustment changed after a write of preferences.json by another process. Raised on the thread that saw the
    /// change (thread pool for the file watcher).
    /// </summary>
    public event EventHandler? Changed
    {
        add
        {
            lock (_gate)
            {
                _changed += value;
                if (_hooked) return;
                _hooked = true;
            }

            Update(_preferences.ReadLatest()); // baseline before the first notification
            _preferences.Changed += OnPreferencesChanged;
        }
        remove
        {
            lock (_gate) _changed -= value;
        }
    }

    /// <summary>Current adjustment (<see cref="RateAdjustment.None"/> when no fee nor custom rate applies).</summary>
    public RateAdjustment Read() => Update(_preferences.ReadLatest()).Adjustment;

    private void OnPreferencesChanged(object? sender, EventArgs e)
    {
        try
        {
            if (!Update(_preferences.ReadLatest()).Changed) return;
            EventHandler? handlers;
            lock (_gate) handlers = _changed;
            handlers?.Invoke(this, EventArgs.Empty);
        }
#pragma warning disable CA1031 // File watcher thread: logged, never rethrown.
        catch (Exception ex)
#pragma warning restore CA1031
        {
            System.Diagnostics.Debug.WriteLine($"Rate adjustment reload failed: {ex.Message}");
        }
    }

    /// <summary>Recomputes the adjustment when <paramref name="latest"/> is a new read of the file.</summary>
    private (RateAdjustment Adjustment, bool Changed) Update(AppPreferences latest)
    {
        lock (_gate)
        {
            if (ReferenceEquals(latest, _source)) return (_current, false);
            _source = latest;

            RateAdjustment next = RateAdjustmentFactory.FromPreferences(latest);
            if (SameAs(next, _current)) return (_current, false);
            _current = next;
            return (next, true);
        }
    }

    // RateAdjustment is a record over a list: its own equality compares the list by reference.
    private static bool SameAs(RateAdjustment a, RateAdjustment b) =>
        a.FeePercent.Equals(b.FeePercent) && a.CustomRates.SequenceEqual(b.CustomRates);
}
