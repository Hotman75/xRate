using System.Globalization;
using xRate.Core.Board;
using xRate.Core.Currencies;
using xRate.Core.Helpers;
using xRate.Core.History;
using xRate.Core.Parsing;
using xRate.Presentation.Board;
using xRate.Presentation.Tests.Fakes;
using xRate.Presentation.Text;
using xRate.Presentation.ViewModels;

namespace xRate.Presentation.Tests.ViewModels;

/// <summary>Phase 11 §3.3 : zoom de la carte graphe (fenêtre, plancher 7 jours, réinitialisation, Ctrl+molette).</summary>
public sealed class ChartViewModelZoomTests : IDisposable
{
    private static readonly CurrencyCode Eur = CurrencyCode.Parse("EUR");
    private static readonly DateOnly Today = new(2026, 11, 30);

    private readonly IDisposable _culture = UserCulture.Override(CultureInfo.GetCultureInfo("en-US"));
    private readonly FakeBoardController _board = new(State("USD", "GBP"));
    private readonly StubHistoryService _history = new();
    private readonly StubPreferences _preferences = new();
    private readonly FakeHistoryRangeService _ranges = new();
    private readonly FakeFileDialogs _files = new();
    private readonly FakeAnnouncer _announcer = new();
    private readonly TimerTimeProvider _clock = new(new DateTimeOffset(2026, 11, 30, 12, 0, 0, TimeSpan.Zero));

    public void Dispose() => _culture.Dispose();

    private static BoardState State(params string[] favorites) => new(
        Eur, "1", 1, AmountDriver.Source,
        favorites.Select(f => new FavoriteQuote(StubCurrencyCatalog.Info(f, f), null, null, null, null)).ToArray(),
        null, null);

    private async Task<ChartViewModel> LoadedAsync()
    {
        _history.Add("EUR", "USD", HistoryRange.Month, 1.08, 1.09);
        _ranges.Add("EUR", "USD", HistoryDetail.Chart, 1.1, 1.2, 1.3);
        var vm = new ChartViewModel(_board, _history, _preferences, _preferences.UpdateAsync, new ImmediateDispatcher(),
            _ranges, _files, false, _clock, announcer: _announcer);
        vm.Resize(300, 140);
        await vm.LoadAsync();
        return vm;
    }

    [Fact]
    public async Task ZoomToDates_ShowsTheWindow_WithoutSavingIt()
    {
        using var vm = await LoadedAsync();
        Assert.True(vm.IsZoomAvailable);
        Assert.False(vm.IsZoomed);
        Assert.False(vm.ResetZoomCommand.CanExecute(null));

        Assert.True(await vm.ZoomToDatesAsync(new DateOnly(2026, 11, 20), new DateOnly(2026, 11, 10)));

        Assert.True(vm.IsZoomed);
        Assert.True(vm.IsCustomRange);
        Assert.True(vm.ResetZoomCommand.CanExecute(null));
        Assert.Equal(new DateOnly(2026, 11, 10), vm.AppliedFrom);
        Assert.Equal(new DateOnly(2026, 11, 20), vm.AppliedTo);
        Assert.Contains("EUR/USD/2026-11-10/2026-11-20/Chart", _ranges.Calls);
        Assert.Equal(3, vm.Layout.Samples.Count);
        Assert.Equal(HistoryRange.Month, vm.Range);
        Assert.Equal(0, _preferences.UpdateCount);
        Assert.Equal("Showing Nov 10 to Nov 20, 2026", _announcer.Last);
        Assert.Equal("Reset zoom", vm.ResetZoomText);
    }

    [Fact]
    public async Task ZoomToDates_WidensToSevenDays()
    {
        using var vm = await LoadedAsync();

        await vm.ZoomToDatesAsync(new DateOnly(2026, 11, 10), new DateOnly(2026, 11, 11));

        Assert.Equal(ZoomWindow.MinDays, vm.AppliedTo!.Value.DayNumber - vm.AppliedFrom!.Value.DayNumber);
        Assert.False(vm.CanZoomIn);
        Assert.False(vm.ZoomInCommand.CanExecute(null));
        await vm.ZoomInCommand.ExecuteAsync(null);
        Assert.Equal(ZoomWindow.MinDays, vm.AppliedTo!.Value.DayNumber - vm.AppliedFrom!.Value.DayNumber);
    }

    [Fact]
    public async Task ZoomToDates_SameWindowTwice_ChangesNothing()
    {
        using var vm = await LoadedAsync();
        await vm.ZoomToDatesAsync(new DateOnly(2026, 11, 10), new DateOnly(2026, 11, 20));

        Assert.False(await vm.ZoomToDatesAsync(new DateOnly(2026, 11, 10), new DateOnly(2026, 11, 20)));
    }

    [Fact]
    public async Task ZoomToDates_SameWindowAsThePresetRange_ChangesNothing()
    {
        using var vm = await LoadedAsync();
        _ranges.Calls.Clear();

        Assert.False(await vm.ZoomToDatesAsync(HistoryRange.Month.From(Today), Today));

        Assert.False(vm.IsZoomed);
        Assert.False(vm.IsCustomRange);
        Assert.Null(_announcer.Last);
        Assert.Empty(_ranges.Calls);
    }

    [Fact]
    public async Task ZoomIn_HalvesTheWindow_ZoomOut_WidensIt()
    {
        using var vm = await LoadedAsync();
        Assert.True(vm.CanZoomIn);
        Assert.True(vm.CanZoomOut);

        await vm.ZoomInCommand.ExecuteAsync(null);
        Assert.Equal(16, vm.AppliedTo!.Value.DayNumber - vm.AppliedFrom!.Value.DayNumber);
        Assert.True(vm.IsZoomed);

        // « - » symétrique de « + » : la fenêtre doublée couvre la plage d'origine (1M), on sort du zoom.
        await vm.ZoomOutCommand.ExecuteAsync(null);
        Assert.False(vm.IsZoomed);
        Assert.False(vm.IsCustomRange);
        Assert.Equal(HistoryRange.Month, vm.Range);
        Assert.Equal("Zoom reset", _announcer.Last);
        Assert.Equal(0, _preferences.UpdateCount);
    }

    [Fact]
    public async Task ZoomOut_Repeated_KeepsWideningPastTheOrigin()
    {
        using var vm = await LoadedAsync();
        int origin = Today.DayNumber - HistoryRange.Month.From(Today).DayNumber;

        await vm.ZoomOutCommand.ExecuteAsync(null);
        Assert.True(vm.IsZoomed);
        Assert.Equal(origin * 2, vm.AppliedTo!.Value.DayNumber - vm.AppliedFrom!.Value.DayNumber);
        Assert.Equal(Today, vm.AppliedTo);

        await vm.ZoomOutCommand.ExecuteAsync(null);
        Assert.Equal(origin * 4, vm.AppliedTo!.Value.DayNumber - vm.AppliedFrom!.Value.DayNumber);

        await vm.ZoomOutCommand.ExecuteAsync(null);
        Assert.Equal(origin * 8, vm.AppliedTo!.Value.DayNumber - vm.AppliedFrom!.Value.DayNumber);
        Assert.True(vm.IsZoomed);
        Assert.Equal(0, _preferences.UpdateCount);
    }

    [Fact]
    public async Task ZoomOut_FromASelectionInsideTheRange_LeavesTheZoomInTwoPresses()
    {
        // Restes phase 11 : avec la lecture au repos sur le dernier point, « - » ne s'élargissait que vers la gauche et
        // ne revenait jamais sur la plage d'origine (bouton Reset toujours là après deux appuis).
        using var vm = await LoadedAsync();
        await vm.ZoomToDatesAsync(new DateOnly(2026, 11, 6), new DateOnly(2026, 11, 16));
        vm.RestHoverOnLastPoint();
        Assert.NotNull(vm.Hover);

        await vm.ZoomOutCommand.ExecuteAsync(null);
        Assert.True(vm.IsZoomed);
        Assert.Equal(new DateOnly(2026, 11, 1), vm.AppliedFrom); // centré sur le 11 novembre, pas collé au bord droit
        Assert.Equal(new DateOnly(2026, 11, 21), vm.AppliedTo);

        vm.RestHoverOnLastPoint();
        await vm.ZoomOutCommand.ExecuteAsync(null);
        Assert.False(vm.IsZoomed);
        Assert.False(vm.IsCustomRange);
        Assert.Equal(HistoryRange.Month, vm.Range);
    }

    [Fact]
    public async Task ZoomIn_PointReadByTheUser_IsThePivot_RestingReadingIsNot()
    {
        using var vm = await LoadedAsync();
        await vm.ZoomToDatesAsync(new DateOnly(2026, 11, 1), new DateOnly(2026, 11, 21));

        vm.RestHoverOnLastPoint();
        await vm.ZoomInCommand.ExecuteAsync(null);
        Assert.Equal(new DateOnly(2026, 11, 6), vm.AppliedFrom); // centre de la fenêtre
        Assert.Equal(new DateOnly(2026, 11, 16), vm.AppliedTo);

        await vm.ResetZoomCommand.ExecuteAsync(null);
        await vm.ZoomToDatesAsync(new DateOnly(2026, 11, 1), new DateOnly(2026, 11, 21));
        vm.HoverIndex(vm.Layout.Samples.Count - 1); // même point (3 novembre : un point par jour dès le 1er), lu par l'utilisateur
        Assert.Equal(new DateOnly(2026, 11, 3), vm.Hover!.Value.Sample.Date);
        await vm.ZoomInCommand.ExecuteAsync(null);
        Assert.Equal(new DateOnly(2026, 11, 2), vm.AppliedFrom); // le point lu garde sa position relative
        Assert.Equal(new DateOnly(2026, 11, 12), vm.AppliedTo);
    }

    [Fact]
    public async Task ZoomOut_DisabledOnTheWholeHistory()
    {
        using var vm = await LoadedAsync();

        await vm.ZoomToDatesAsync(QueryDateParser.MinDate, Today);

        Assert.False(vm.CanZoomOut);
        Assert.False(vm.ZoomOutCommand.CanExecute(null));
    }

    [Fact]
    public async Task ResetZoom_BackToThePresetRange()
    {
        using var vm = await LoadedAsync();
        await vm.ZoomInCommand.ExecuteAsync(null);
        await vm.ZoomInCommand.ExecuteAsync(null);

        await vm.ResetZoomCommand.ExecuteAsync(null);

        Assert.False(vm.IsZoomed);
        Assert.False(vm.IsCustomRange);
        Assert.Equal(HistoryRange.Month, vm.Range);
        Assert.Equal(2, vm.Layout.Samples.Count);
        Assert.Equal("Zoom reset", _announcer.Last);
        Assert.False(vm.ResetZoomCommand.CanExecute(null));
    }

    [Fact]
    public async Task ResetZoom_BackToTheFreeRangeShownBefore()
    {
        using var vm = await LoadedAsync();
        vm.CustomFrom = new DateOnly(2024, 1, 1);
        vm.CustomTo = new DateOnly(2024, 3, 1);
        await vm.ApplyCustomRangeCommand.ExecuteAsync(null);
        await vm.ZoomInCommand.ExecuteAsync(null);
        Assert.NotEqual(new DateOnly(2024, 1, 1), vm.AppliedFrom);

        await vm.ResetZoomCommand.ExecuteAsync(null);

        Assert.False(vm.IsZoomed);
        Assert.True(vm.IsCustomRange);
        Assert.Equal(new DateOnly(2024, 1, 1), vm.AppliedFrom);
        Assert.Equal(new DateOnly(2024, 3, 1), vm.AppliedTo);
    }

    [Fact]
    public async Task RangeSegment_ClearsTheZoom()
    {
        using var vm = await LoadedAsync();
        await vm.ZoomInCommand.ExecuteAsync(null);

        await vm.SelectRangeCommand.ExecuteAsync(HistoryRange.Month);

        Assert.False(vm.IsZoomed);
        Assert.False(vm.IsCustomRange);
        Assert.False(vm.ResetZoomCommand.CanExecute(null));
    }

    [Fact]
    public async Task CustomFlyout_ClearsTheZoom()
    {
        using var vm = await LoadedAsync();
        await vm.ZoomInCommand.ExecuteAsync(null);

        vm.CustomFrom = new DateOnly(2024, 1, 1);
        vm.CustomTo = new DateOnly(2024, 3, 1);
        await vm.ApplyCustomRangeCommand.ExecuteAsync(null);

        Assert.False(vm.IsZoomed);
        Assert.True(vm.IsCustomRange);
    }

    [Fact]
    public async Task StepRange_NextAndPrevious_PersistedAndAnnounced()
    {
        using var vm = await LoadedAsync();

        Assert.True(await vm.StepRange(+1));

        Assert.Equal(HistoryRange.ThreeMonths, vm.Range);
        Assert.Equal(HistoryRange.ThreeMonths, _preferences.Current.ChartRange);
        Assert.Equal(EnglishAppTexts.Instance.RangeAccessibleName(HistoryRange.ThreeMonths), _announcer.Last);

        Assert.True(await vm.StepRange(-1));
        Assert.True(await vm.StepRange(-1));
        Assert.Equal(HistoryRange.Week, vm.Range);
    }

    [Fact]
    public async Task StepRange_DoesNotWrapAround()
    {
        using var vm = await LoadedAsync();
        await vm.SelectRangeCommand.ExecuteAsync(HistoryRange.Week);

        Assert.False(await vm.StepRange(-1));
        Assert.Equal(HistoryRange.Week, vm.Range);

        await vm.SelectRangeCommand.ExecuteAsync(HistoryRange.Max);
        int writes = _preferences.UpdateCount;
        Assert.False(await vm.StepRange(+1));
        Assert.Equal(HistoryRange.Max, vm.Range);
        Assert.Equal(writes, _preferences.UpdateCount);
        Assert.False(await vm.StepRange(0));
    }

    [Fact]
    public async Task StepRange_FromAZoomedWindow_StartsFromTheNearestPreset()
    {
        using var vm = await LoadedAsync();
        await vm.ZoomToDatesAsync(new DateOnly(2026, 11, 10), new DateOnly(2026, 11, 20)); // ~ 1W

        Assert.True(await vm.StepRange(+1));

        Assert.Equal(HistoryRange.Month, vm.Range);
        Assert.False(vm.IsZoomed);
        Assert.False(vm.IsCustomRange);
    }

    [Fact]
    public async Task StepRange_FromAWindowAtTheEndOfTheLadder_GoesToTheNearestPreset()
    {
        using var vm = await LoadedAsync();
        await vm.ZoomToDatesAsync(new DateOnly(2026, 11, 10), new DateOnly(2026, 11, 20)); // ~ 1W

        Assert.True(await vm.StepRange(-1));

        Assert.Equal(HistoryRange.Week, vm.Range);
        Assert.False(vm.IsCustomRange);
        Assert.Equal(HistoryRange.Week, _preferences.Current.ChartRange);
    }

    [Fact]
    public async Task OldConstructor_HasNoZoom()
    {
        using var vm = new ChartViewModel(_board, _history, _preferences, _preferences.UpdateAsync, new ImmediateDispatcher());

        Assert.False(vm.IsZoomAvailable);
        Assert.False(vm.CanZoomIn);
        Assert.False(vm.CanZoomOut);
        Assert.False(await vm.ZoomToDatesAsync(new DateOnly(2026, 11, 10), new DateOnly(2026, 11, 20)));
        Assert.False(vm.IsZoomed);
    }
}
