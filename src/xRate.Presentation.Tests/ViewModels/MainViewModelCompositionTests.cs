using xRate.Presentation.Abstractions;
using xRate.Presentation.Board;
using xRate.Presentation.Tests.Fakes;
using xRate.Presentation.Text;
using xRate.Presentation.ViewModels;
using static xRate.Presentation.Tests.Fakes.BoardStates;

namespace xRate.Presentation.Tests.ViewModels;

/// <summary>Composition de MainViewModel (P7), activation et annonce du résultat après saisie source (P10).</summary>
public sealed class MainViewModelCompositionTests
{
    private static readonly TimeSpan Pause = TimeSpan.FromSeconds(1);

    /// <summary>Saisie « text » dans la source : EUR text → USD ×1,1, GBP ×0,85.</summary>
    private static BoardState Typed(string text, double? amount, string? selected = null) => Default(selected) with
    {
        SourceText = text,
        Amount = amount,
        Quotes =
        [
            Quote("USD", amount * 1.1, 1.1),
            Quote("GBP", amount * 0.85, 0.85),
            Quote("JPY", null, null),
        ],
    };

    // ---------- Composition ----------

    [Fact]
    public void Full_constructor_composes_every_part()
    {
        using var f = new MainViewModelFixture(composed: true);

        Assert.NotNull(f.Vm.Source);
        Assert.NotNull(f.Vm.Favorites);
        Assert.NotNull(f.Vm.Sync);
        Assert.NotNull(f.Vm.CopyFeedback);
        Assert.NotNull(f.Vm.Chart);
        Assert.NotNull(f.Vm.Picker);
        Assert.NotNull(f.Vm.Settings);
        Assert.NotNull(f.Vm.DefaultPair);
    }

    [Fact]
    public void Full_constructor_uses_the_settings_it_is_given()
    {
        using var f = new MainViewModelFixture();
        var settings = new SettingsViewModel(f.Preferences, f.Preferences.UpdateAsync, f.Dispatcher);

        using var vm = new MainViewModel(
            f.Board, f.Rates, f.Clipboard, f.Announcer, f.Dispatcher, EnglishAppTexts.Instance, f.Clock, f.Services,
            settings);

        Assert.Same(settings, vm.Settings);
    }

    [Fact]
    public async Task Without_range_service_chart_and_favorites_share_one_comparison_session()
    {
        using var f = new MainViewModelFixture(composed: true);
        // Écriture refusée : seule la valeur optimiste de la session partagée peut atteindre la liste.
        f.Preferences.UpdateFailure = new IOException("locked");

        await f.Vm.Chart!.ToggleCompareCommand.ExecuteAsync(null);

        Assert.False(f.Preferences.Current.IsChartCompare);
        Assert.True(f.Vm.Chart.IsCompare);
        Assert.True(f.Vm.Favorites.IsCompareMode);
    }

    [Fact]
    public void Base_constructor_keeps_the_base_screen_only()
    {
        var board = new FakeBoardController(Default());
        using var vm = new MainViewModel(
            board, new FakeRatesService(), new FakeClipboard(), new FakeAnnouncer(), new ImmediateDispatcher(),
            EnglishAppTexts.Instance, new TimerTimeProvider(DateTimeOffset.UnixEpoch));

        Assert.NotNull(vm.Source);
        Assert.NotNull(vm.Favorites);
        Assert.Null(vm.Chart);
        Assert.Null(vm.Picker);
        Assert.Null(vm.Settings);
        Assert.Null(vm.DefaultPair);
        Assert.Equal("EUR", vm.Source.Currency?.Name); // sans catalogue : le code tient lieu de nom
    }

    [Fact]
    public void Source_card_uses_the_catalog()
    {
        using var f = new MainViewModelFixture(composed: true);

        Assert.Equal("Euro", f.Vm.Source.Currency?.Name);
        Assert.Equal("€", f.Vm.Source.Currency?.Symbol);
    }

    [Fact]
    public void Favorites_follow_the_sparklines_preference()
    {
        using var f = new MainViewModelFixture(composed: true);
        Assert.True(f.Favorites.ShowSparklines);

        f.Preferences.ChangeExternally(p => p.ShowSparklines = false);

        Assert.False(f.Favorites.ShowSparklines);
        Assert.False(f.Vm.Settings!.ShowSparklines);
    }

    [Fact]
    public void Chart_follows_the_board_pair()
    {
        using var f = new MainViewModelFixture(Default(selected: "GBP"), composed: true);

        Assert.Equal(Code("EUR"), f.Vm.Chart!.Base);
        Assert.Equal(Code("GBP"), f.Vm.Chart.Quote);
    }

    [Fact]
    public void Picker_opened_for_add_hides_the_source_and_the_favorites()
    {
        using var f = new MainViewModelFixture(composed: true);
        var session = f.Vm.Picker!;

        Assert.True(session.OpenForAdd());

        Assert.Equal(CurrencyPickerMode.AddFavorite, session.Mode);
        Assert.Equal(["CHF"], session.Picker.Results.Select(c => c.Code.Value));
    }

    [Fact]
    public void Picker_change_source_goes_to_the_board()
    {
        using var f = new MainViewModelFixture(composed: true);
        var session = f.Vm.Picker!;
        session.OpenForSource();

        session.Picker.ChooseCommand.Execute(session.Picker.Results.Single(c => c.Code.Value == "CHF"));

        Assert.Contains("SetSource:CHF", f.Board.Calls);
        Assert.False(session.IsOpen);
    }

    [Fact]
    public void Default_pair_reads_the_store()
    {
        using var f = new MainViewModelFixture(Default(selected: "USD"), composed: true);

        Assert.Equal(new DefaultPair(Code("EUR"), Code("USD")), f.Vm.DefaultPair!.Default);
        Assert.True(f.Vm.DefaultPair.IsCurrentPairDefault);
    }

    // ---------- Activation ----------

    [Fact]
    public async Task Activation_refreshes_if_stale_and_rereads_the_default_pair()
    {
        using var f = new MainViewModelFixture(Default(selected: "USD"), composed: true);
        int loads = f.DefaultPairs.LoadCount;
        f.DefaultPairs.Stored = new DefaultPair(Code("GBP"), Code("JPY")); // réécrit par l'extension v1

        await f.Vm.OnActivatedAsync(TestContext.Current.CancellationToken);

        Assert.Contains("RefreshIfStaleAsync", f.Board.Calls);
        Assert.True(f.DefaultPairs.LoadCount > loads);
        Assert.Equal(new DefaultPair(Code("GBP"), Code("JPY")), f.Vm.DefaultPair!.Default);
        Assert.False(f.Vm.DefaultPair.IsCurrentPairDefault);
    }

    [Fact]
    public async Task Activation_updates_the_sync_row()
    {
        using var f = new MainViewModelFixture(composed: true);
        string before = f.Vm.Sync.Text;
        f.Rates.LastSyncUtc = f.Clock.GetUtcNow().UtcDateTime.AddMinutes(-5); // sans événement

        await f.Vm.OnActivatedAsync(TestContext.Current.CancellationToken);

        Assert.NotEqual(before, f.Vm.Sync.Text);
    }

    [Fact]
    public async Task Activation_after_dispose_does_nothing()
    {
        var f = new MainViewModelFixture(composed: true);
        f.Dispose();

        await f.Vm.OnActivatedAsync(TestContext.Current.CancellationToken);

        Assert.DoesNotContain("RefreshIfStaleAsync", f.Board.Calls);
    }

    [Fact]
    public async Task Activation_refreshes_at_most_once_per_minute()
    {
        using var f = new MainViewModelFixture(composed: true);
        f.Board.RefreshIfStaleResult = true; // périmé, essai lancé (hors ligne : toujours périmé)
        var ct = TestContext.Current.CancellationToken;

        await f.Vm.OnActivatedAsync(ct);
        await f.Vm.OnActivatedAsync(ct); // Alt+Tab
        Assert.Equal(1, f.Board.Calls.Count(c => c == "RefreshIfStaleAsync"));

        f.Clock.Advance(TimeSpan.FromSeconds(59));
        await f.Vm.OnActivatedAsync(ct);
        Assert.Equal(1, f.Board.Calls.Count(c => c == "RefreshIfStaleAsync"));

        f.Clock.Advance(TimeSpan.FromSeconds(1));
        await f.Vm.OnActivatedAsync(ct);
        Assert.Equal(2, f.Board.Calls.Count(c => c == "RefreshIfStaleAsync"));
    }

    [Fact]
    public async Task Activation_not_stale_does_not_count_as_an_attempt()
    {
        using var f = new MainViewModelFixture(composed: true);
        f.Board.RefreshIfStaleResult = false;
        var ct = TestContext.Current.CancellationToken;

        await f.Vm.OnActivatedAsync(ct);
        await f.Vm.OnActivatedAsync(ct);

        Assert.Equal(2, f.Board.Calls.Count(c => c == "RefreshIfStaleAsync"));
    }

    [Fact]
    public async Task Activation_refresh_failure_is_caught_and_throttled()
    {
        using var f = new MainViewModelFixture(composed: true);
        f.Board.RefreshIfStaleFailure = new HttpRequestException("offline");
        var ct = TestContext.Current.CancellationToken;

        await f.Vm.OnActivatedAsync(ct); // ne lève pas
        await f.Vm.OnActivatedAsync(ct);

        Assert.Equal(1, f.Board.Calls.Count(c => c == "RefreshIfStaleAsync"));
    }

    // ---------- Annonce du résultat (P10) ----------

    [Fact]
    public void Typing_announces_the_result_after_a_pause_only()
    {
        using var f = new MainViewModelFixture(composed: true);

        f.Board.Publish(Typed("2", 2));
        f.Clock.Advance(TimeSpan.FromMilliseconds(500));
        f.Board.Publish(Typed("20", 20));
        f.Clock.Advance(TimeSpan.FromMilliseconds(500));
        f.Board.Publish(Typed("200", 200));
        f.Clock.Advance(Pause - TimeSpan.FromMilliseconds(1));
        Assert.Empty(f.Announcer.Messages);

        f.Clock.Advance(TimeSpan.FromMilliseconds(1));

        Assert.Equal(["200 EUR equals 220 USD"], f.Announcer.Messages);
        f.Clock.Advance(TimeSpan.FromSeconds(5));
        Assert.Single(f.Announcer.Messages);
    }

    [Fact]
    public void Announcement_targets_the_selected_favorite()
    {
        using var f = new MainViewModelFixture(Default(selected: "GBP"), composed: true);

        f.Board.Publish(Typed("1000", 1000, selected: "GBP"));
        f.Clock.Advance(Pause);

        Assert.Equal(["1,000 EUR equals 850 GBP"], f.Announcer.Messages);
    }

    [Fact]
    public void Announcement_follows_the_culture()
    {
        using var f = new MainViewModelFixture(culture: "fr-FR", composed: true);

        f.Board.Publish(Typed("12,5", 12.5));
        f.Clock.Advance(Pause);

        Assert.Equal(["12,5 EUR equals 13,75 USD"], f.Announcer.Messages);
    }

    [Fact]
    public void Invalid_amount_is_not_announced()
    {
        using var f = new MainViewModelFixture(composed: true);

        f.Board.Publish(Typed("10/0", null) with { Error = "Amount too high" });
        f.Clock.Advance(Pause);

        Assert.Empty(f.Announcer.Messages);
    }

    [Fact]
    public void Changes_other_than_typing_are_not_announced()
    {
        using var f = new MainViewModelFixture(composed: true);

        f.Board.Publish(Default(selected: "GBP"));                                       // sélection
        f.Board.Publish(Default() with { Source = Code("USD"), SourceText = "110" });   // Swap, changement de source
        f.Board.Publish(Default() with { Driver = new AmountDriver(Code("USD"), 50) }); // ligne épinglée
        f.Clock.Advance(Pause);

        Assert.Empty(f.Announcer.Messages);
    }

    [Fact]
    public void Row_edit_cancels_the_pending_announcement()
    {
        using var f = new MainViewModelFixture(composed: true);

        f.Board.Publish(Typed("200", 200));
        f.Board.Publish(Typed("200", 200) with { Driver = new AmountDriver(Code("USD"), 50) });
        f.Clock.Advance(Pause);

        Assert.Empty(f.Announcer.Messages);
    }

    [Fact]
    public void Announcement_waits_for_the_ui_thread()
    {
        var board = new FakeBoardController(Default());
        var dispatcher = new QueuedDispatcher { HasThreadAccess = true };
        var announcer = new FakeAnnouncer();
        var clock = new TimerTimeProvider(DateTimeOffset.UnixEpoch);
        using var vm = new MainViewModel(
            board, new FakeRatesService(), new FakeClipboard(), announcer, dispatcher, EnglishAppTexts.Instance, clock);

        announcer.Messages.Clear(); // "Last sync unknown" à la construction
        board.Publish(Typed("200", 200));
        clock.Advance(Pause);
        Assert.Empty(announcer.Messages);

        dispatcher.RunAll();

        Assert.Equal(["200 EUR equals 220 USD"], announcer.Messages);
    }

    // ---------- Dispose ----------

    [Fact]
    public void Dispose_drops_the_pending_announcement()
    {
        var f = new MainViewModelFixture(composed: true);
        f.Board.Publish(Typed("200", 200));

        f.Dispose();
        f.Clock.Advance(Pause);

        Assert.Empty(f.Announcer.Messages);
    }

    [Fact]
    public void Dispose_unsubscribes_every_part()
    {
        var f = new MainViewModelFixture(composed: true);
        var defaultPair = f.Vm.DefaultPair!;
        var chart = f.Vm.Chart!;
        f.Dispose();

        f.Preferences.ChangeExternally(p => p.ShowSparklines = false);
        f.Board.Publish(Default(selected: "GBP") with { Source = Code("USD") });

        Assert.True(f.Favorites.ShowSparklines);
        Assert.Equal(Code("EUR"), f.Vm.Source.Code);
        Assert.Equal(new DefaultPair(Code("EUR"), Code("USD")), defaultPair.CurrentPair);
        Assert.Equal(Code("EUR"), chart.Base);
    }

    [Fact]
    public void Dispose_twice_is_harmless()
    {
        var f = new MainViewModelFixture(composed: true);
        f.Dispose();
        f.Vm.Dispose();
    }
}
