using xRate.Core.Models;
using xRate.Core.Settings;
using xRate.Presentation.Tests.Fakes;
using xRate.Presentation.Widgets;

namespace xRate.Presentation.Tests.Widgets;

public class WidgetSyncBridgeTests
{
    private static readonly DateTime Sync1 = new(2026, 12, 1, 10, 0, 0, DateTimeKind.Utc);

    private readonly FakeRatesService _rates = new() { LastSyncUtc = Sync1 };
    private readonly FakePreferencesService _preferences = new(new AppPreferences
    {
        SourceCurrency = "EUR", Favorites = ["USD", "GBP"]
    });
    private readonly FakeWidgetRefresher _widgets = new();
    private readonly TimerTimeProvider _time = new(new DateTimeOffset(2026, 12, 1, 10, 0, 0, TimeSpan.Zero));

    private WidgetSyncBridge Create() => new(_rates, _preferences, _widgets, _time);

    private static readonly TimeSpan JustBefore = TimeSpan.FromSeconds(1.9);

    [Fact]
    public void Constructed_NothingPushed()
    {
        using var bridge = Create();

        _time.Advance(TimeSpan.FromMinutes(1));

        Assert.Equal(0, _widgets.RefreshCount);
    }

    [Fact]
    public void SuccessfulSync_PushedAfterTwoSeconds()
    {
        using var bridge = Create();

        _rates.LastSyncUtc = Sync1.AddHours(1);
        _rates.RaiseSyncStateChanged();
        _time.Advance(JustBefore);
        Assert.Equal(0, _widgets.RefreshCount);

        _time.Advance(TimeSpan.FromSeconds(0.1));
        Assert.Equal(1, _widgets.RefreshCount);
        Assert.False(bridge.IsPending);
    }

    [Fact]
    public void SameSyncOrFailedSync_NotPushed()
    {
        using var bridge = Create();

        _rates.RaiseSyncStateChanged();
        _rates.LastSyncUtc = Sync1.AddHours(1);
        _rates.LastSyncStatus = SyncStatus.Offline;
        _rates.RaiseSyncStateChanged();
        _rates.LastSyncStatus = SyncStatus.Ok;
        _rates.IsSyncing = true;
        _rates.RaiseSyncStateChanged();
        _time.Advance(TimeSpan.FromSeconds(5));

        Assert.Equal(0, _widgets.RefreshCount);
    }

    [Fact]
    public void FavoritesChanged_Pushed()
    {
        using var bridge = Create();

        _preferences.ReplaceExternally(new AppPreferences { SourceCurrency = "EUR", Favorites = ["GBP", "USD"] });
        _time.Advance(TimeSpan.FromSeconds(2));

        Assert.Equal(1, _widgets.RefreshCount);
    }

    [Fact]
    public void SourceChanged_Pushed()
    {
        using var bridge = Create();

        _preferences.ReplaceExternally(new AppPreferences { SourceCurrency = "CHF", Favorites = ["USD", "GBP"] });
        _time.Advance(TimeSpan.FromSeconds(2));

        Assert.Equal(1, _widgets.RefreshCount);
    }

    [Fact]
    public void OtherPreferenceChanged_NotPushed()
    {
        using var bridge = Create();

        _preferences.ReplaceExternally(new AppPreferences
        {
            SourceCurrency = "eur", Favorites = ["usd", "gbp"], Theme = AppTheme.Dark, LastAmountText = "42"
        });
        _time.Advance(TimeSpan.FromSeconds(5));

        Assert.Equal(0, _widgets.RefreshCount);
    }

    [Fact]
    public void Burst_GroupedIntoOnePush()
    {
        using var bridge = Create();

        _preferences.ReplaceExternally(new AppPreferences { SourceCurrency = "CHF", Favorites = ["USD"] });
        _time.Advance(TimeSpan.FromSeconds(1));
        _rates.LastSyncUtc = Sync1.AddHours(1);
        _rates.RaiseSyncStateChanged();
        _preferences.ReplaceExternally(new AppPreferences { SourceCurrency = "CHF", Favorites = ["USD", "JPY"] });
        _time.Advance(TimeSpan.FromSeconds(1));

        Assert.Equal(1, _widgets.RefreshCount);

        _time.Advance(TimeSpan.FromSeconds(5));
        Assert.Equal(1, _widgets.RefreshCount);
    }

    [Fact]
    public void ChangeAfterPush_PushedAgain()
    {
        using var bridge = Create();
        _preferences.ReplaceExternally(new AppPreferences { SourceCurrency = "CHF", Favorites = ["USD"] });
        _time.Advance(TimeSpan.FromSeconds(2));

        _preferences.ReplaceExternally(new AppPreferences { SourceCurrency = "EUR", Favorites = ["USD"] });
        _time.Advance(TimeSpan.FromSeconds(2));

        Assert.Equal(2, _widgets.RefreshCount);
    }

    [Fact]
    public void RefresherFails_Swallowed()
    {
        _widgets.Failure = new InvalidOperationException("no board");
        using var bridge = Create();

        _preferences.ReplaceExternally(new AppPreferences { SourceCurrency = "CHF" });
        _time.Advance(TimeSpan.FromSeconds(2));

        Assert.Equal(1, _widgets.RefreshCount);
    }

    [Fact]
    public void Disposed_PendingPushCanceled()
    {
        var bridge = Create();
        _preferences.ReplaceExternally(new AppPreferences { SourceCurrency = "CHF" });

        bridge.Dispose();
        _time.Advance(TimeSpan.FromSeconds(5));
        _preferences.ReplaceExternally(new AppPreferences { SourceCurrency = "JPY" });
        _time.Advance(TimeSpan.FromSeconds(5));

        Assert.Equal(0, _widgets.RefreshCount);
    }
}
