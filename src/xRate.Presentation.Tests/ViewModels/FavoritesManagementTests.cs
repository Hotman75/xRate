using System.ComponentModel;
using System.Globalization;
using xRate.Core.Board;
using xRate.Core.Helpers;
using xRate.Core.Settings;
using xRate.Presentation.Abstractions;
using xRate.Presentation.Board;
using xRate.Presentation.Tests.Fakes;
using xRate.Presentation.Text;
using xRate.Presentation.ViewModels;
using static xRate.Presentation.Tests.Fakes.BoardStates;

namespace xRate.Presentation.Tests.ViewModels;

/// <summary>
/// Gestion des favorites (P2) : mini-courbes suivant les préférences, limite d'ajout, retrait,
/// Move up / Move down aux bornes, stabilité des lignes lors des projections.
/// </summary>
public class FavoritesManagementTests
{
    /// <summary>FavoritesViewModel branché sur des préférences ; projette l'état du contrôleur à chaque publication.</summary>
    private sealed class Context : IDisposable
    {
        private readonly IDisposable _culture;

        public Context(AppPreferences? preferences = null, IUiDispatcher? dispatcher = null, BoardState? initial = null)
        {
            _culture = UserCulture.Override(CultureInfo.GetCultureInfo("en-US"));
            Preferences = new FakePreferencesService(preferences);
            Board = new FakeBoardController(initial ?? Default(selected: "USD"));
            var clock = new TimerTimeProvider(new DateTimeOffset(2026, 6, 15, 12, 0, 0, TimeSpan.Zero));
            Copy = new CopyFeedbackViewModel(new FakeClipboard(), EnglishAppTexts.Instance, new FakeAnnouncer(), new ImmediateDispatcher(), clock);
            Vm = new FavoritesViewModel(
                Board, Copy, new FakeAnnouncer(), EnglishAppTexts.Instance, Preferences, dispatcher ?? new ImmediateDispatcher());
            Vm.Apply(Board.State);
            Board.StateChanged += (_, _) => Vm.Apply(Board.State);
        }

        public FakePreferencesService Preferences { get; }

        public FakeBoardController Board { get; }

        public CopyFeedbackViewModel Copy { get; }

        public FavoritesViewModel Vm { get; }

        public FavoriteRowViewModel Row(string code) => Vm.Rows.Single(r => r.Code.Value == code);

        public void Dispose()
        {
            Vm.Dispose();
            Copy.Dispose();
            _culture.Dispose();
        }
    }

    private static BoardState WithQuotes(int count)
    {
        string[] codes = ["USD", "GBP", "JPY", "CHF", "CAD", "AUD", "NZD", "SEK", "NOK", "DKK", "PLN", "CZK", "HUF"];
        var quotes = new List<FavoriteQuote>();
        for (int i = 0; i < count; i++) quotes.Add(Quote(codes[i], 10 + i, 1 + i));
        return Default() with { Quotes = quotes };
    }

    // ---------- Mini-courbes ----------

    [Fact]
    public void ShowSparklines_InitialFromPreferences_CopiedToRows()
    {
        using var c = new Context(new AppPreferences { ShowSparklines = false });

        Assert.False(c.Vm.ShowSparklines);
        Assert.All(c.Vm.Rows, r => Assert.False(r.ShowSparkline));
    }

    [Fact]
    public void ShowSparklines_FollowsPreferencesChanged()
    {
        using var c = new Context(new AppPreferences { ShowSparklines = true });
        var changed = new List<string?>();
        c.Vm.PropertyChanged += (_, e) => changed.Add(e.PropertyName);

        c.Preferences.ReplaceExternally(new AppPreferences { ShowSparklines = false });

        Assert.False(c.Vm.ShowSparklines);
        Assert.All(c.Vm.Rows, r => Assert.False(r.ShowSparkline));
        Assert.Contains(nameof(FavoritesViewModel.ShowSparklines), changed);

        c.Preferences.ReplaceExternally(new AppPreferences { ShowSparklines = true });

        Assert.True(c.Vm.ShowSparklines);
        Assert.All(c.Vm.Rows, r => Assert.True(r.ShowSparkline));
    }

    [Fact]
    public void ShowSparklines_NewRowGetsCurrentValue()
    {
        using var c = new Context(new AppPreferences { ShowSparklines = false });

        c.Board.Publish(c.Board.State with { Quotes = [.. c.Board.State.Quotes, Quote("CHF", 95, 0.95)] });

        Assert.False(c.Row("CHF").ShowSparkline);
    }

    [Fact]
    public void ShowSparklines_ChangeOffUiThread_AppliedOnDispatcher()
    {
        var dispatcher = new QueuedDispatcher { HasThreadAccess = true };
        using var c = new Context(new AppPreferences { ShowSparklines = true }, dispatcher);
        dispatcher.HasThreadAccess = false;

        c.Preferences.ReplaceExternally(new AppPreferences { ShowSparklines = false });

        Assert.True(c.Vm.ShowSparklines);
        dispatcher.RunAll();
        Assert.False(c.Vm.ShowSparklines);
    }

    [Fact]
    public void Dispose_StopsFollowingPreferences()
    {
        using var c = new Context(new AppPreferences { ShowSparklines = true });

        c.Vm.Dispose();
        c.Preferences.ReplaceExternally(new AppPreferences { ShowSparklines = false });

        Assert.True(c.Vm.ShowSparklines);
    }

    [Fact]
    public void ShowSparklines_WithoutPreferencesService_True()
    {
        using var f = new MainViewModelFixture();

        Assert.True(f.Favorites.ShowSparklines);
        Assert.All(f.Favorites.Rows, r => Assert.True(r.ShowSparkline));
    }

    // ---------- Limite ----------

    [Fact]
    public void CanAdd_FalseAtLimit_NotifiedWithCount()
    {
        using var c = new Context(initial: WithQuotes(AppPreferences.MaxFavorites - 1));
        Assert.True(c.Vm.CanAdd);
        var changed = new List<string?>();
        c.Vm.PropertyChanged += (_, e) => changed.Add(e.PropertyName);

        c.Board.Publish(WithQuotes(AppPreferences.MaxFavorites));

        Assert.False(c.Vm.CanAdd);
        Assert.Contains(nameof(FavoritesViewModel.CanAdd), changed);

        c.Board.Publish(WithQuotes(0));

        Assert.True(c.Vm.CanAdd);
        Assert.Equal(0, c.Vm.Count);
    }

    // ---------- Retrait ----------

    [Fact]
    public void RemoveCommand_CallsBoard()
    {
        using var c = new Context();

        c.Row("GBP").RemoveCommand.Execute(null);

        Assert.Equal(["RemoveFavorite:GBP"], c.Board.Calls);
    }

    [Fact]
    public void RemoveSelected_RemovesSelectedRow_IgnoredWhileEditing()
    {
        using var c = new Context();

        Assert.True(c.Vm.RemoveSelected());
        Assert.Equal(["RemoveFavorite:USD"], c.Board.Calls);

        c.Board.Calls.Clear();
        Assert.True(c.Vm.BeginEdit(c.Row("USD")));
        Assert.False(c.Vm.RemoveSelected());
        Assert.Empty(c.Board.Calls);
    }

    [Fact]
    public void RemoveSelected_NoSelection_False()
    {
        using var c = new Context(initial: Default());

        Assert.False(c.Vm.RemoveSelected());
        Assert.Empty(c.Board.Calls);
    }

    [Fact]
    public void Remove_WhileEditing_EditLosesFocusFirst()
    {
        using var c = new Context();
        var usd = c.Row("USD");
        c.Vm.BeginEdit(usd);

        c.Row("GBP").RemoveCommand.Execute(null);

        Assert.False(c.Vm.IsEditing);
        Assert.False(usd.IsEditing);
        Assert.Equal(["RemoveFavorite:GBP"], c.Board.Calls);
    }

    // ---------- Déplacement ----------

    [Fact]
    public void MoveCommands_CanExecuteAtBounds()
    {
        using var c = new Context();

        Assert.False(c.Row("USD").MoveUpCommand.CanExecute(null));
        Assert.True(c.Row("USD").MoveDownCommand.CanExecute(null));
        Assert.True(c.Row("GBP").MoveUpCommand.CanExecute(null));
        Assert.True(c.Row("GBP").MoveDownCommand.CanExecute(null));
        Assert.True(c.Row("JPY").MoveUpCommand.CanExecute(null));
        Assert.False(c.Row("JPY").MoveDownCommand.CanExecute(null));
    }

    [Fact]
    public void MoveCommands_CallBoardWithIndexes()
    {
        using var c = new Context();

        c.Row("GBP").MoveUpCommand.Execute(null);
        c.Row("GBP").MoveDownCommand.Execute(null);

        Assert.Equal(["MoveFavorite:1:0", "MoveFavorite:1:2"], c.Board.Calls);
    }

    [Fact]
    public void Move_OutOfBounds_NoBoardCall()
    {
        using var c = new Context();

        Assert.False(c.Vm.MoveUp(c.Row("USD")));
        Assert.False(c.Vm.MoveDown(c.Row("JPY")));
        Assert.Empty(c.Board.Calls);
    }

    [Fact]
    public void MoveCommands_CanExecuteUpdatedAfterReorder()
    {
        using var c = new Context();
        var usd = c.Row("USD");
        int notified = 0;
        usd.MoveUpCommand.CanExecuteChanged += (_, _) => notified++;
        var q = c.Board.State.Quotes;

        c.Board.Publish(c.Board.State with { Quotes = [q[1], q[0], q[2]] });

        Assert.True(usd.MoveUpCommand.CanExecute(null));
        Assert.False(c.Row("GBP").MoveUpCommand.CanExecute(null));
        Assert.Equal(1, notified);
    }

    // ---------- Stabilité des lignes (risque §9 : Rows reconstruit) ----------

    [Fact]
    public void Rows_UpdatedInPlace_InstancesSelectionAndEditKept()
    {
        using var c = new Context();
        var usd = c.Row("USD");
        var gbp = c.Row("GBP");
        var jpy = c.Row("JPY");
        c.Vm.BeginEdit(usd);
        usd.EditText = "12";
        int resets = 0;
        c.Vm.Rows.CollectionChanged += (_, e) =>
        {
            if (e.Action is System.Collections.Specialized.NotifyCollectionChangedAction.Reset) resets++;
        };

        // Nouveaux montants (rafraîchissement des taux) : mêmes instances, rien de reconstruit.
        c.Board.Publish(c.Board.State with { Quotes = [Quote("USD", 120, 1.2), Quote("GBP", 90, 0.9), Quote("JPY", 16000, 160)] });

        Assert.Equal([usd, gbp, jpy], c.Vm.Rows);
        Assert.Equal(120, usd.Amount);
        Assert.Same(usd, c.Vm.SelectedRow);
        Assert.True(usd.IsSelected);
        Assert.Same(usd, c.Vm.EditingRow);
        Assert.True(usd.IsEditing);
        Assert.Equal("12", usd.EditText);

        // Réordonnancement : déplacement, pas de recréation.
        var q = c.Board.State.Quotes;
        c.Board.Publish(c.Board.State with { Quotes = [q[2], q[0], q[1]] });

        Assert.Equal([jpy, usd, gbp], c.Vm.Rows);
        Assert.Same(usd, c.Vm.EditingRow);
        Assert.Same(usd, c.Vm.SelectedRow);

        // Retrait d'une autre ligne : les autres instances et l'édition restent.
        c.Board.Publish(c.Board.State with { Quotes = [q[2], q[0]] });

        Assert.Equal([jpy, usd], c.Vm.Rows);
        Assert.Same(usd, c.Vm.EditingRow);
        Assert.Equal("12", usd.EditText);
        Assert.Equal(0, resets);
    }

    [Fact]
    public void Rows_PropertyChangedOnlyForChangedValues()
    {
        using var c = new Context();
        var gbp = c.Row("GBP");
        var changed = new List<string?>();
        ((INotifyPropertyChanged)gbp).PropertyChanged += (_, e) => changed.Add(e.PropertyName);

        c.Board.Publish(c.Board.State with { Selected = Code("JPY") });

        Assert.DoesNotContain(nameof(FavoriteRowViewModel.AmountText), changed);
        Assert.DoesNotContain(nameof(FavoriteRowViewModel.Currency), changed);
    }
}
