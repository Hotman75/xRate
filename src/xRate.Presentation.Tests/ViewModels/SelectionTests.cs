using static xRate.Presentation.Tests.Fakes.BoardStates;

namespace xRate.Presentation.Tests.ViewModels;

/// <summary>Sélection de la ligne (paire du graphe) : projection, clic, flèches ↑↓.</summary>
public class SelectionTests
{
    [Fact]
    public void Projection_SelectedFromState()
    {
        using var f = new MainViewModelFixture(Default(selected: "GBP"));

        Assert.Same(f.Row("GBP"), f.Favorites.SelectedRow);
        Assert.True(f.Row("GBP").IsSelected);
        Assert.False(f.Row("USD").IsSelected);

        f.Board.Publish(f.Board.State with { Selected = Code("USD") });

        Assert.Same(f.Row("USD"), f.Favorites.SelectedRow);
        Assert.False(f.Row("GBP").IsSelected);
    }

    [Fact]
    public void Select_Click_CallsController_AlreadySelectedIgnored()
    {
        using var f = new MainViewModelFixture(Default(selected: "USD"));

        f.Row("USD").SelectCommand.Execute(null);
        f.Row("GBP").SelectCommand.Execute(null);

        Assert.Equal(["Select:GBP"], f.Board.Calls);
    }

    [Fact]
    public void SelectNext_NoSelection_SelectsFirst()
    {
        using var f = new MainViewModelFixture();

        f.Favorites.SelectNextCommand.Execute(null);

        Assert.Equal(["Select:USD"], f.Board.Calls);
    }

    [Fact]
    public void SelectPrevious_NoSelection_SelectsLast()
    {
        using var f = new MainViewModelFixture();

        f.Favorites.SelectPreviousCommand.Execute(null);

        Assert.Equal(["Select:JPY"], f.Board.Calls);
    }

    [Fact]
    public void SelectNextPrevious_MoveFromSelection()
    {
        using var f = new MainViewModelFixture(Default(selected: "GBP"));

        f.Favorites.SelectNextCommand.Execute(null);
        f.Favorites.SelectPreviousCommand.Execute(null);

        Assert.Equal(["Select:JPY", "Select:USD"], f.Board.Calls);
    }

    [Fact]
    public void SelectNextPrevious_StopAtEnds()
    {
        using var first = new MainViewModelFixture(Default(selected: "USD"));
        first.Favorites.SelectPreviousCommand.Execute(null);
        Assert.Empty(first.Board.Calls);

        using var last = new MainViewModelFixture(Default(selected: "JPY"));
        last.Favorites.SelectNextCommand.Execute(null);
        Assert.Empty(last.Board.Calls);
    }

    [Fact]
    public void SelectNext_WhileEditing_Ignored()
    {
        using var f = new MainViewModelFixture(Default(selected: "USD"));
        f.Favorites.BeginEdit(f.Row("USD"));

        f.Favorites.SelectNextCommand.Execute(null);

        Assert.Empty(f.Board.Calls);
        Assert.True(f.Row("USD").IsEditing);
    }

    [Fact]
    public void SelectNext_EmptyList_NoCall()
    {
        using var f = new MainViewModelFixture(Default() with { Quotes = [] });

        f.Favorites.SelectNextCommand.Execute(null);

        Assert.Empty(f.Board.Calls);
    }
}
