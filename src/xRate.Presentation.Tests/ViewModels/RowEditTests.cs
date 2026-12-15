using xRate.Presentation.Board;
using xRate.Presentation.Tests.Fakes;
using xRate.Presentation.ViewModels;
using static xRate.Presentation.Tests.Fakes.BoardStates;

namespace xRate.Presentation.Tests.ViewModels;

/// <summary>State machine of editing in the row.</summary>
public class RowEditTests
{
    private static MainViewModelFixture SelectedUsd() => new(Default(selected: "USD"));

    // ---------- Entering edit ----------

    [Fact]
    public void BeginEdit_SelectedRow_ShowsFormattedAmountSelected_NoBoardCall()
    {
        using var f = SelectedUsd();
        var usd = f.Row("USD");

        Assert.True(f.Favorites.BeginEdit(usd));

        Assert.True(usd.IsEditing);
        Assert.Equal("110", usd.EditText);
        Assert.True(usd.SelectAllOnEdit);
        Assert.False(usd.HasEditError);
        Assert.Same(usd, f.Favorites.EditingRow);
        Assert.True(f.Favorites.IsEditing);
        Assert.Equal("Amount in USD", usd.EditLabel);
        Assert.Empty(f.Board.Calls);
    }

    [Fact]
    public void BeginEdit_RowWithoutRate_Refused()
    {
        using var f = SelectedUsd();
        var jpy = f.Row("JPY");

        Assert.False(jpy.IsEditable);
        Assert.False(jpy.BeginEditCommand.CanExecute(null));
        Assert.False(f.Favorites.BeginEdit(jpy));
        Assert.False(jpy.IsEditing);
        Assert.Empty(f.Board.Calls);
    }

    [Fact]
    public void BeginEdit_UnselectedRow_SelectsThenEdits()
    {
        using var f = SelectedUsd();
        var gbp = f.Row("GBP");

        f.Favorites.DoubleTap(gbp);

        Assert.Equal(["Select:GBP"], f.Board.Calls);
        Assert.True(gbp.IsEditing);
        Assert.Equal("85", gbp.EditText);
    }

    [Fact]
    public void TapAmount_UnselectedRow_OnlySelects()
    {
        using var f = SelectedUsd();
        var gbp = f.Row("GBP");

        gbp.TapAmount();

        Assert.Equal(["Select:GBP"], f.Board.Calls);
        Assert.False(gbp.IsEditing);
    }

    [Fact]
    public void TapAmount_SelectedRow_Edits()
    {
        using var f = SelectedUsd();
        var usd = f.Row("USD");

        usd.TapAmount();

        Assert.True(usd.IsEditing);
        Assert.Empty(f.Board.Calls);
    }

    [Fact]
    public void EditSelected_TypedDigit_ReplacesTextAndRecalculates()
    {
        using var f = SelectedUsd();
        var usd = f.Row("USD");

        Assert.True(f.Favorites.EditSelected("5"));

        Assert.True(usd.IsEditing);
        Assert.Equal("5", usd.EditText);
        Assert.False(usd.SelectAllOnEdit);
        Assert.Equal(["SetRowText:USD:5"], f.Board.Calls);
        Assert.True(f.Favorites.Edit!.IsModified);
    }

    [Fact]
    public void EditSelected_NoSelection_ReturnsFalse()
    {
        using var f = new MainViewModelFixture();

        Assert.False(f.Favorites.EditSelected());
        Assert.False(f.Favorites.IsEditing);
    }

    [Fact]
    public void BeginEditCommand_F2_Edits()
    {
        using var f = SelectedUsd();
        var usd = f.Row("USD");

        usd.BeginEditCommand.Execute(null);

        Assert.True(usd.IsEditing);
    }

    // ---------- Frappe ----------

    [Fact]
    public void UpdateEditText_EachValidKeystroke_RecalculatesBoard()
    {
        using var f = SelectedUsd();
        var usd = f.Row("USD");
        f.Favorites.BeginEdit(usd);

        usd.UpdateEditText("2");
        usd.UpdateEditText("20");
        usd.UpdateEditText("200");

        Assert.Equal(["SetRowText:USD:2", "SetRowText:USD:20", "SetRowText:USD:200"], f.Board.Calls);
        Assert.Equal("200", usd.EditText);
        Assert.Equal("200", f.Favorites.Edit!.LastAppliedText);
    }

    [Fact]
    public void UpdateEditText_EntryTextUnchanged_NoRecalculation()
    {
        using var f = SelectedUsd();
        var usd = f.Row("USD");
        f.Favorites.BeginEdit(usd);

        usd.UpdateEditText("110");

        Assert.Empty(f.Board.Calls);
        Assert.False(f.Favorites.Edit!.IsModified);
    }

    [Fact]
    public void UpdateEditText_BackToEntryTextAfterChange_Recalculates()
    {
        using var f = SelectedUsd();
        var usd = f.Row("USD");
        f.Favorites.BeginEdit(usd);

        usd.UpdateEditText("11");
        usd.UpdateEditText("110");

        Assert.Equal(["SetRowText:USD:11", "SetRowText:USD:110"], f.Board.Calls);
    }

    [Fact]
    public void UpdateEditText_EmptyOrInvalid_KeepsLastValidCalculation()
    {
        using var f = SelectedUsd();
        var usd = f.Row("USD");
        f.Favorites.BeginEdit(usd);
        usd.UpdateEditText("20");

        usd.UpdateEditText("  ");
        f.Board.RowTextResult = false;
        usd.UpdateEditText("20+");

        Assert.Equal(["SetRowText:USD:20", "SetRowText:USD:20+"], f.Board.Calls);
        Assert.Equal("20", f.Favorites.Edit!.LastAppliedText);
        Assert.Equal("20+", usd.EditText);
        Assert.False(usd.HasEditError);
        Assert.True(usd.IsEditing);
    }

    [Fact]
    public void UpdateEditText_NotEditing_Ignored()
    {
        using var f = SelectedUsd();

        f.Row("USD").UpdateEditText("5");

        Assert.Empty(f.Board.Calls);
    }

    // ---------- Enter (commit) ----------

    [Fact]
    public void Commit_Unchanged_EndsWithoutRecalculationOrAnnouncement()
    {
        using var f = SelectedUsd();
        var usd = f.Row("USD");
        FavoriteRowViewModel? ended = null;
        f.Favorites.EditEnded += (_, row) => ended = row;
        f.Favorites.BeginEdit(usd);

        Assert.True(f.Favorites.CommitEdit(usd));

        Assert.False(usd.IsEditing);
        Assert.Null(f.Favorites.EditingRow);
        Assert.Same(usd, ended);
        Assert.Empty(f.Board.Calls);
        Assert.Empty(f.Announcer.Messages);
    }

    [Fact]
    public void Commit_Valid_EndsAndAnnouncesEquality()
    {
        using var f = SelectedUsd();
        var usd = f.Row("USD");
        f.Favorites.BeginEdit(usd);
        usd.UpdateEditText("100");
        f.Board.Publish(f.Board.State with
        {
            SourceText = "90.91",
            Amount = 90.909,
            Driver = AmountDriver.Row(Code("USD"), 100),
            Quotes = [Quote("USD", 100, 1.1), Quote("GBP", 77.27, 0.85), Quote("JPY", null, null)],
        });

        usd.CommitEditCommand.Execute(null);

        Assert.False(usd.IsEditing);
        Assert.Equal(["SetRowText:USD:100"], f.Board.Calls);
        Assert.Equal(["100 USD equals 90.91 EUR"], f.Announcer.Messages);
    }

    [Fact]
    public void Commit_Invalid_StaysEditingWithError_ThenValidKeystrokeClearsIt()
    {
        using var f = SelectedUsd();
        var usd = f.Row("USD");
        f.Favorites.BeginEdit(usd);
        f.Board.RowTextResult = false;
        usd.UpdateEditText("abc");

        Assert.False(f.Favorites.CommitEdit(usd));
        Assert.True(usd.IsEditing);
        Assert.True(usd.HasEditError);

        f.Board.RowTextResult = true;
        usd.UpdateEditText("12");
        Assert.False(usd.HasEditError);
        Assert.True(f.Favorites.CommitEdit(usd));
        Assert.False(usd.IsEditing);
    }

    [Fact]
    public void Commit_Empty_StaysEditingWithError()
    {
        using var f = SelectedUsd();
        var usd = f.Row("USD");
        f.Favorites.BeginEdit(usd);
        usd.UpdateEditText("");

        Assert.False(f.Favorites.CommitEdit(usd));

        Assert.True(usd.IsEditing);
        Assert.True(usd.HasEditError);
        Assert.Empty(f.Board.Calls);
    }

    [Fact]
    public void Commit_TextNotYetApplied_IsAppliedOnce()
    {
        using var f = SelectedUsd();
        var usd = f.Row("USD");
        f.Favorites.BeginEdit(usd);
        f.Board.RowTextResult = false;
        usd.UpdateEditText("50");
        f.Board.RowTextResult = true;

        Assert.True(f.Favorites.CommitEdit(usd));

        Assert.Equal(["SetRowText:USD:50", "SetRowText:USD:50"], f.Board.Calls);
    }

    // ---------- Escape ----------

    [Fact]
    public void Cancel_AfterChange_SourceDriver_RestoresSourceText()
    {
        using var f = SelectedUsd();
        var usd = f.Row("USD");
        f.Favorites.BeginEdit(usd);
        usd.UpdateEditText("500");

        usd.CancelEditCommand.Execute(null);

        Assert.False(usd.IsEditing);
        Assert.Equal(["SetRowText:USD:500", "SetSourceText:100"], f.Board.Calls);
        Assert.Empty(f.Announcer.Messages);
    }

    [Fact]
    public void Cancel_AfterChange_PinnedDriver_RestoresPinnedAmount()
    {
        var pinned = Default(selected: "GBP") with { Driver = AmountDriver.Row(Code("GBP"), 85.125) };
        using var f = new MainViewModelFixture(pinned, "fr-FR");
        var gbp = f.Row("GBP");
        f.Favorites.BeginEdit(gbp);
        gbp.UpdateEditText("90");

        f.Favorites.CancelEdit(gbp);

        Assert.Equal(["SetRowText:GBP:90", "SetRowText:GBP:85,125"], f.Board.Calls);
    }

    [Theory]
    [InlineData(1.0 / 3, "0.3333333333333333")] // 16 digits: beyond the former 15-decimal format
    [InlineData(0.00001, "0.00001")]            // never "1E-05" notation (unreadable by the evaluator)
    public void Cancel_AfterChange_PinnedDriver_RestoresExactAmount(double amount, string expected)
    {
        var pinned = Default(selected: "GBP") with { Driver = AmountDriver.Row(Code("GBP"), amount) };
        using var f = new MainViewModelFixture(pinned);
        var gbp = f.Row("GBP");
        f.Favorites.BeginEdit(gbp);
        gbp.UpdateEditText("90");

        f.Favorites.CancelEdit(gbp);

        Assert.Equal(["SetRowText:GBP:90", $"SetRowText:GBP:{expected}"], f.Board.Calls);
    }

    [Fact]
    public void Cancel_Unchanged_NoBoardCall()
    {
        using var f = SelectedUsd();
        var usd = f.Row("USD");
        f.Favorites.BeginEdit(usd);
        usd.UpdateEditText("1");
        f.Board.Calls.Clear();
        f.Favorites.CancelEdit(usd);
        f.Board.Calls.Clear();

        f.Favorites.BeginEdit(usd);
        f.Favorites.CancelEdit(usd);

        Assert.Empty(f.Board.Calls);
        Assert.False(usd.IsEditing);
    }

    // ---------- Focus loss ----------

    [Fact]
    public void LoseFocus_ValidAndModified_Commits()
    {
        using var f = SelectedUsd();
        var usd = f.Row("USD");
        f.Favorites.BeginEdit(usd);
        usd.UpdateEditText("200");

        usd.LoseFocus();

        Assert.False(usd.IsEditing);
        Assert.Equal(["SetRowText:USD:200"], f.Board.Calls);
        Assert.Single(f.Announcer.Messages);
    }

    [Fact]
    public void LoseFocus_Unchanged_EndsSilently()
    {
        using var f = SelectedUsd();
        var usd = f.Row("USD");
        f.Favorites.BeginEdit(usd);

        usd.LoseFocus();

        Assert.False(usd.IsEditing);
        Assert.Empty(f.Board.Calls);
        Assert.Empty(f.Announcer.Messages);
    }

    [Fact]
    public void LoseFocus_Invalid_Cancels()
    {
        using var f = SelectedUsd();
        var usd = f.Row("USD");
        f.Favorites.BeginEdit(usd);
        usd.UpdateEditText("200");
        f.Board.RowTextResult = false;
        usd.UpdateEditText("200/");

        usd.LoseFocus();

        Assert.False(usd.IsEditing);
        Assert.Equal(["SetRowText:USD:200", "SetRowText:USD:200/", "SetRowText:USD:200/", "SetSourceText:100"], f.Board.Calls);
        Assert.Empty(f.Announcer.Messages);
    }

    [Theory]
    [InlineData("")]
    [InlineData("200/")]
    [InlineData("200")]
    public void ClearSource_WhileEditing_DropsTheEdit_NothingRestored(string text)
    {
        using var f = SelectedUsd();
        var usd = f.Row("USD");
        f.Favorites.BeginEdit(usd);
        usd.UpdateEditText("150");
        f.Board.RowTextResult = !text.EndsWith('/');
        usd.UpdateEditText(text);

        f.Vm.Source.ClearText();
        usd.LoseFocus();    // the field loses the focus afterwards

        Assert.False(usd.IsEditing);
        Assert.Equal("SetSourceText:", f.Board.Calls[^1]);
        Assert.Empty(f.Announcer.Messages);
    }

    [Fact]
    public void BeginEdit_OtherRowWhileEditing_FirstLosesFocus()
    {
        using var f = SelectedUsd();
        var usd = f.Row("USD");
        var gbp = f.Row("GBP");
        f.Favorites.BeginEdit(usd);
        usd.UpdateEditText("200");

        f.Favorites.BeginEdit(gbp);

        Assert.False(usd.IsEditing);
        Assert.True(gbp.IsEditing);
        Assert.Same(gbp, f.Favorites.EditingRow);
        Assert.Equal(["SetRowText:USD:200", "Select:GBP"], f.Board.Calls);
    }

    [Fact]
    public void Select_OtherRowWhileEditing_FirstLosesFocus()
    {
        using var f = SelectedUsd();
        var usd = f.Row("USD");
        f.Favorites.BeginEdit(usd);

        f.Row("GBP").SelectCommand.Execute(null);

        Assert.False(usd.IsEditing);
        Assert.Equal(["Select:GBP"], f.Board.Calls);
    }

    // ---------- State changes during editing ----------

    [Fact]
    public void StateChanged_WhileEditing_KeepsEditTextUpdatesOthers()
    {
        using var f = SelectedUsd();
        var usd = f.Row("USD");
        f.Favorites.BeginEdit(usd);
        usd.UpdateEditText("220");

        f.Board.Publish(f.Board.State with
        {
            Amount = 200,
            Driver = AmountDriver.Row(Code("USD"), 220),
            Quotes = [Quote("USD", 220, 1.1), Quote("GBP", 170, 0.85), Quote("JPY", null, null)],
        });

        Assert.True(usd.IsEditing);
        Assert.Equal("220", usd.EditText);
        Assert.Equal("220.00", usd.AmountText);
        Assert.Equal("170.00", f.Row("GBP").AmountText);
        Assert.Equal("200.00", f.Vm.Source.Text);
        Assert.True(f.Vm.Source.IsDrivenByRow);
    }

    [Fact]
    public void StateChanged_EditedRowRemoved_DropsEdit()
    {
        using var f = SelectedUsd();
        var usd = f.Row("USD");
        f.Favorites.BeginEdit(usd);
        usd.UpdateEditText("5");

        f.Board.Publish(f.Board.State with { Quotes = [Quote("GBP", 85, 0.85)], Selected = Code("GBP") });

        Assert.False(f.Favorites.IsEditing);
        Assert.False(usd.IsEditing);
        Assert.Null(f.Favorites.Edit);
        Assert.Equal(["SetRowText:USD:5"], f.Board.Calls);
    }

    [Fact]
    public void StateChanged_SourceChanged_DropsEdit()
    {
        using var f = SelectedUsd();
        var usd = f.Row("USD");
        f.Favorites.BeginEdit(usd);

        f.Board.Publish(f.Board.State with { Source = Code("CHF") });

        Assert.False(usd.IsEditing);
    }

    [Fact]
    public void StateChanged_EditedRowLosesRate_EndsEdit()
    {
        using var f = SelectedUsd();
        var usd = f.Row("USD");
        var ended = new List<FavoriteRowViewModel>();
        f.Favorites.EditEnded += (_, row) => ended.Add(row);
        f.Favorites.BeginEdit(usd);
        usd.UpdateEditText("5");

        f.Board.Publish(f.Board.State with
        {
            Quotes = [Quote("USD", null, null), Quote("GBP", 85, 0.85), Quote("JPY", null, null)],
        });

        Assert.False(usd.IsEditable);
        Assert.False(usd.IsEditing);
        Assert.False(f.Favorites.IsEditing);
        Assert.Null(f.Favorites.Edit);
        Assert.Equal([usd], ended);
        Assert.Equal(["SetRowText:USD:5"], f.Board.Calls); // no controller callback during its publication
    }
}
