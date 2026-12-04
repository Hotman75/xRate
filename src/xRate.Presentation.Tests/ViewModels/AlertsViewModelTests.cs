using xRate.Core.Alerts;
using xRate.Core.Board;
using xRate.Core.Currencies;
using xRate.Presentation.Abstractions;
using xRate.Presentation.Board;
using xRate.Presentation.Tests.Fakes;
using xRate.Presentation.Text;
using static xRate.Presentation.Tests.Fakes.BoardStates;

namespace xRate.Presentation.Tests.ViewModels;

public sealed class AlertsViewModelTests : IDisposable
{
    private readonly AlertsTestContext _ctx = new();

    public void Dispose() => _ctx.Dispose();

    private static CancellationToken Ct => TestContext.Current.CancellationToken;

    [Fact]
    public void Initial_EmptyCanAddNoStatus()
    {
        Assert.Empty(_ctx.Vm.Items);
        Assert.False(_ctx.Vm.HasItems);
        Assert.True(_ctx.Vm.CanAdd);
        Assert.Equal(string.Empty, _ctx.Vm.StatusText);
        Assert.Null(_ctx.Vm.Editor);
    }

    [Fact]
    public async Task LoadAsync_ProjectsItems()
    {
        _ctx.Store.Alerts.Add(TestAlerts.Create(threshold: 1.1));
        _ctx.Store.Alerts.Add(TestAlerts.Create(quote: "GBP", direction: AlertDirection.Below, threshold: 0.8, enabled: false));

        await _ctx.Vm.LoadAsync(Ct);

        Assert.True(_ctx.Vm.HasItems);
        Assert.Equal(["EUR/USD above 1.1000", "EUR/GBP below 0.8000"], _ctx.Vm.Items.Select(i => i.Summary));
        Assert.Equal(["Active", "Off"], _ctx.Vm.Items.Select(i => i.StatusText));
        Assert.Equal([true, false], _ctx.Vm.Items.Select(i => i.IsEnabled));
    }

    [Fact]
    public async Task Reload_KeepsItemInstances()
    {
        var alert = TestAlerts.Create();
        _ctx.Store.Alerts.Add(alert);
        await _ctx.Vm.LoadAsync(Ct);
        var item = _ctx.Vm.Items[0];

        _ctx.Store.Alerts[0] = alert with { Threshold = 1.2 };
        await _ctx.Vm.LoadAsync(Ct);

        Assert.Same(item, _ctx.Vm.Items[0]);
        Assert.Equal("EUR/USD above 1.2000", item.Summary);
    }

    [Fact]
    public async Task ManagerChanged_Reloads()
    {
        _ctx.Store.Alerts.Add(TestAlerts.Create());

        _ctx.Manager.RaiseChanged();
        await Task.Yield();

        Assert.Single(_ctx.Vm.Items);
    }

    [Fact]
    public void ManagerChanged_OffUiThread_PostedToDispatcher()
    {
        var dispatcher = new QueuedDispatcher();
        using var ctx = new AlertsTestContext(dispatcher: dispatcher);
        ctx.Store.Alerts.Add(TestAlerts.Create());

        ctx.Manager.RaiseChanged();
        Assert.Empty(ctx.Vm.Items);
        Assert.Equal(1, dispatcher.Pending);

        dispatcher.RunAll();
        Assert.Single(ctx.Vm.Items);
    }

    [Fact]
    public async Task Status_NotificationsOff()
    {
        _ctx.Store.Alerts.Add(TestAlerts.Create());
        _ctx.Notifier.IsAvailable = false;

        await _ctx.Vm.LoadAsync(Ct);

        Assert.Equal(EnglishAppTexts.Instance.AlertsNotificationsOff, _ctx.Vm.StatusText);
        Assert.True(_ctx.Vm.HasStatus);
    }

    [Fact]
    public async Task Status_BackgroundDenied()
    {
        _ctx.Store.Alerts.Add(TestAlerts.Create());
        _ctx.Task.Access = BackgroundAccess.Denied;
        await _ctx.Vm.LoadAsync(Ct);
        Assert.Equal(string.Empty, _ctx.Vm.StatusText);

        await _ctx.Schedule.SyncAsync(Ct);

        Assert.Equal(EnglishAppTexts.Instance.AlertsBackgroundOff, _ctx.Vm.StatusText);
    }

    [Fact]
    public void Status_NoAlert_Empty()
    {
        _ctx.Notifier.IsAvailable = false;

        _ctx.Vm.RefreshStatus();

        Assert.Equal(string.Empty, _ctx.Vm.StatusText);
    }

    [Fact]
    public void BeginCreate_OpensEditorWithCurrentRate()
    {
        AlertEditorViewModelArgs? requested = null;
        _ctx.Vm.EditorRequested += (_, e) => requested = new(e);

        var editor = _ctx.Vm.BeginCreate(Code("GBP"));

        Assert.NotNull(editor);
        Assert.Same(editor, _ctx.Vm.Editor);
        Assert.Same(editor, requested?.Editor);
        Assert.Equal("Alert for EUR to GBP", editor.Title);
        Assert.Equal("0.8500", editor.ThresholdText);
        Assert.Equal(0.85, editor.CurrentRate);
        Assert.False(editor.IsEditing);
    }

    [Fact]
    public void BeginCreate_Source_Null() => Assert.Null(_ctx.Vm.BeginCreate(Code("EUR")));

    [Fact]
    public async Task BeginCreate_ListFull_AnnouncesAndNull()
    {
        for (int i = 0; i < AlertValidator.MaxAlerts; i++) _ctx.Store.Alerts.Add(TestAlerts.Create(threshold: 1 + i / 100.0));
        await _ctx.Vm.LoadAsync(Ct);

        Assert.False(_ctx.Vm.CanAdd);
        Assert.Null(_ctx.Vm.BeginCreate(Code("USD")));
        Assert.Equal(EnglishAppTexts.Instance.AlertErrorTooMany, _ctx.Announcer.Last);
    }

    [Fact]
    public void BeginCreateForSelection_SelectedPair()
    {
        var editor = _ctx.Vm.BeginCreateForSelection();

        Assert.NotNull(editor);
        Assert.Equal(Code("USD"), editor.Quote);
        Assert.Equal("1.1000", editor.ThresholdText);
    }

    [Fact]
    public void BeginCreate_FavoriteMenu_NotInline()
    {
        var editor = _ctx.Vm.BeginCreate(Code("GBP"));

        Assert.Same(editor, _ctx.Vm.Editor);
        Assert.Null(_ctx.Vm.InlineEditor);
    }

    [Fact]
    public void BeginCreateForSelection_Inline()
    {
        var editor = _ctx.Vm.BeginCreateForSelection();

        Assert.Same(editor, _ctx.Vm.InlineEditor);
    }

    [Fact]
    public async Task BeginEdit_Inline()
    {
        _ctx.Store.Alerts.Add(TestAlerts.Create());
        await _ctx.Vm.LoadAsync(Ct);

        var editor = _ctx.Vm.BeginEdit(_ctx.Vm.Items[0]);

        Assert.Same(editor, _ctx.Vm.InlineEditor);
    }

    [Fact]
    public void FavoriteMenuEditor_ReplacesInline_InlineCleared()
    {
        var inline = _ctx.Vm.BeginCreateForSelection()!;
        bool inlineClosed = false;
        inline.Closed += (_, _) => inlineClosed = true;

        var flyout = _ctx.Vm.BeginCreate(Code("GBP"));

        Assert.True(inlineClosed);
        Assert.Same(flyout, _ctx.Vm.Editor);
        Assert.Null(_ctx.Vm.InlineEditor);
    }

    [Fact]
    public void CancelInlineEditor_ClosesInlineOnly()
    {
        Assert.NotNull(_ctx.Vm.BeginCreateForSelection());
        _ctx.Vm.CancelInlineEditor();
        Assert.Null(_ctx.Vm.InlineEditor);
        Assert.Null(_ctx.Vm.Editor);

        var flyout = _ctx.Vm.BeginCreate(Code("GBP"));
        _ctx.Vm.CancelInlineEditor();
        Assert.Same(flyout, _ctx.Vm.Editor);
    }

    [Fact]
    public void NoFavorite_CannotAdd()
    {
        using var ctx = new AlertsTestContext(new BoardState(Code("EUR"), "1", 1, AmountDriver.Source, [], null, null));

        Assert.False(ctx.Vm.CanAdd);
        Assert.False(ctx.Vm.NewAlertCommand.CanExecute(null));
        Assert.Null(ctx.Vm.BeginCreateForSelection());
    }

    [Fact]
    public void BoardChanged_CanAddFollows()
    {
        _ctx.Board.Publish(new BoardState(Code("EUR"), "1", 1, AmountDriver.Source, [], null, null));
        Assert.False(_ctx.Vm.CanAdd);

        _ctx.Board.Publish(Default());
        Assert.True(_ctx.Vm.CanAdd);
    }

    [Fact]
    public async Task Save_New_AddsAnnouncesSyncsReloadsCloses()
    {
        var editor = _ctx.Vm.BeginCreate(Code("USD"))!;
        bool closed = false;
        editor.Closed += (_, _) => closed = true;
        editor.ThresholdText = "1.2";
        editor.Rearm = true;

        await editor.SaveCommand.ExecuteAsync(null);

        Assert.Equal(["Add:EUR/USD:Above:1.2:True"], _ctx.Manager.Calls);
        Assert.Equal(1.1, _ctx.Manager.LastRate);
        Assert.Equal(EnglishAppTexts.Instance.AlertSaved, _ctx.Announcer.Last);
        Assert.Equal(1, _ctx.Task.RegisterCount);
        Assert.Single(_ctx.Vm.Items);
        Assert.True(closed);
        Assert.Null(_ctx.Vm.Editor);
    }

    [Fact]
    public async Task Save_TooMany_ErrorShownEditorOpen()
    {
        var editor = _ctx.Vm.BeginCreate(Code("USD"))!;
        _ctx.Manager.ForcedError = AlertValidationError.TooManyAlerts;

        await editor.SaveCommand.ExecuteAsync(null);

        Assert.Equal(EnglishAppTexts.Instance.AlertErrorTooMany, editor.ErrorText);
        Assert.Same(editor, _ctx.Vm.Editor);
        Assert.Empty(_ctx.Announcer.Messages);
    }

    [Fact]
    public async Task Save_Throws_SaveFailed()
    {
        var editor = _ctx.Vm.BeginCreate(Code("USD"))!;
        _ctx.Manager.WriteFailure = new TimeoutException("lock");

        await editor.SaveCommand.ExecuteAsync(null);

        Assert.Equal(EnglishAppTexts.Instance.AlertErrorSaveFailed, editor.ErrorText);
        Assert.False(editor.IsBusy);
    }

    [Fact]
    public async Task BeginEdit_PrefilledAndUpdate()
    {
        var alert = TestAlerts.Create(quote: "GBP", direction: AlertDirection.Below, threshold: 0.8, rearm: true);
        _ctx.Store.Alerts.Add(alert);
        await _ctx.Vm.LoadAsync(Ct);

        var editor = _ctx.Vm.BeginEdit(_ctx.Vm.Items[0])!;

        Assert.True(editor.IsEditing);
        Assert.False(editor.IsAbove);
        Assert.True(editor.Rearm);
        Assert.Equal("0.8", editor.ThresholdText);

        editor.ThresholdText = "0.75";
        await editor.SaveCommand.ExecuteAsync(null);

        Assert.Equal([$"Update:{alert.Id}:Below:0.75:True"], _ctx.Manager.Calls);
        Assert.Equal("EUR/GBP below 0.7500", _ctx.Vm.Items[0].Summary);
    }

    [Fact]
    public async Task ItemEditCommand_OpensEditor()
    {
        _ctx.Store.Alerts.Add(TestAlerts.Create());
        await _ctx.Vm.LoadAsync(Ct);

        _ctx.Vm.Items[0].EditCommand.Execute(null);

        Assert.Equal(_ctx.Vm.Items[0].Id, _ctx.Vm.Editor?.AlertId);
    }

    [Fact]
    public void OpeningAnotherEditor_ClosesThePrevious()
    {
        var first = _ctx.Vm.BeginCreate(Code("USD"))!;
        bool closed = false;
        first.Closed += (_, _) => closed = true;

        var second = _ctx.Vm.BeginCreate(Code("GBP"));

        Assert.True(closed);
        Assert.Same(second, _ctx.Vm.Editor);
    }

    [Fact]
    public async Task Delete_RemovesAnnouncesUnregisters()
    {
        _ctx.Store.Alerts.Add(TestAlerts.Create());
        await _ctx.Vm.LoadAsync(Ct);

        await _ctx.Vm.Items[0].DeleteCommand.ExecuteAsync(null);

        Assert.Empty(_ctx.Vm.Items);
        Assert.False(_ctx.Vm.HasItems);
        Assert.Equal(EnglishAppTexts.Instance.AlertDeleted, _ctx.Announcer.Last);
        Assert.Equal(1, _ctx.Task.UnregisterCount);
    }

    [Fact]
    public async Task Delete_ClosesEditorOfSameAlert()
    {
        _ctx.Store.Alerts.Add(TestAlerts.Create());
        await _ctx.Vm.LoadAsync(Ct);
        var item = _ctx.Vm.Items[0];
        _ctx.Vm.BeginEdit(item);

        await _ctx.Vm.DeleteAsync(item);

        Assert.Null(_ctx.Vm.Editor);
    }

    [Fact]
    public async Task Toggle_Off_WritesAndSyncs()
    {
        var alert = TestAlerts.Create();
        _ctx.Store.Alerts.Add(alert);
        await _ctx.Vm.LoadAsync(Ct);

        _ctx.Vm.Items[0].IsEnabled = false;
        await Task.Yield();

        Assert.Equal([$"SetEnabled:{alert.Id}:False"], _ctx.Manager.Calls);
        Assert.Equal(1, _ctx.Task.UnregisterCount);
        Assert.Equal("Off", _ctx.Vm.Items[0].StatusText);
    }

    [Fact]
    public async Task Toggle_On_PassesCurrentRate()
    {
        _ctx.Store.Alerts.Add(TestAlerts.Create(enabled: false));
        await _ctx.Vm.LoadAsync(Ct);

        await _ctx.Vm.SetEnabledAsync(_ctx.Vm.Items[0], true);

        Assert.Equal(1.1, _ctx.Manager.LastRate);
        Assert.Equal(1, _ctx.Task.RegisterCount);
        Assert.True(_ctx.Vm.Items[0].IsEnabled);
    }

    [Fact]
    public async Task Toggle_Failure_SwitchPutBack()
    {
        _ctx.Store.Alerts.Add(TestAlerts.Create());
        await _ctx.Vm.LoadAsync(Ct);
        _ctx.Manager.WriteFailure = new IOException("disk");

        _ctx.Vm.Items[0].IsEnabled = false;
        await Task.Yield();

        Assert.True(_ctx.Vm.Items[0].IsEnabled);
    }

    [Fact]
    public async Task Reload_DoesNotWriteBack()
    {
        var alert = TestAlerts.Create();
        _ctx.Store.Alerts.Add(alert);
        await _ctx.Vm.LoadAsync(Ct);

        _ctx.Store.Alerts[0] = alert with { IsEnabled = false };
        await _ctx.Vm.LoadAsync(Ct);

        Assert.False(_ctx.Vm.Items[0].IsEnabled);
        Assert.Empty(_ctx.Manager.Calls);
    }

    [Fact]
    public void RateOf_InversePairAndLookup()
    {
        using var ctx = new AlertsTestContext(rateLookup: (b, q) => b == "CHF" && q == "CAD" ? 1.6 : null);

        Assert.Equal(1 / 1.1, ctx.Vm.RateOf("USD", "EUR")!.Value, 12);
        Assert.Equal(1.6, ctx.Vm.RateOf("CHF", "CAD"));
        Assert.Null(ctx.Vm.RateOf("EUR", "JPY"));
        Assert.Null(ctx.Vm.RateOf("XXXXXX", "EUR"));
    }

    [Fact]
    public void Disposed_IgnoresChanges()
    {
        _ctx.Vm.Dispose();
        _ctx.Store.Alerts.Add(TestAlerts.Create());

        _ctx.Manager.RaiseChanged();

        Assert.Empty(_ctx.Vm.Items);
        Assert.Null(_ctx.Vm.BeginCreate(Code("USD")));
    }

    private sealed record AlertEditorViewModelArgs(xRate.Presentation.ViewModels.AlertEditorViewModel Editor);
}
