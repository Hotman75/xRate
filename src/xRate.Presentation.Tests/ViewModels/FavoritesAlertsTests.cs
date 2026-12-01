using System.Globalization;
using xRate.Core.Helpers;
using xRate.Presentation.Tests.Fakes;
using xRate.Presentation.Text;
using xRate.Presentation.ViewModels;
using static xRate.Presentation.Tests.Fakes.BoardStates;

namespace xRate.Presentation.Tests.ViewModels;

/// <summary>"Create alert…" from a favorite row.</summary>
public sealed class FavoritesAlertsTests : IDisposable
{
    private readonly IDisposable _culture;
    private readonly FakeBoardController _board = new(Default(selected: "USD"));
    private readonly CopyFeedbackViewModel _copy;
    private readonly FavoritesViewModel _vm;

    public FavoritesAlertsTests()
    {
        _culture = UserCulture.Override(CultureInfo.GetCultureInfo("en-US"));
        var clock = new TimerTimeProvider(new DateTimeOffset(2026, 12, 1, 12, 0, 0, TimeSpan.Zero));
        _copy = new CopyFeedbackViewModel(new FakeClipboard(), EnglishAppTexts.Instance, new FakeAnnouncer(), new ImmediateDispatcher(), clock);
        _vm = new FavoritesViewModel(
            _board, _copy, new FakeAnnouncer(), EnglishAppTexts.Instance, new FakePreferencesService(), new ImmediateDispatcher());
        _vm.Apply(_board.State);
    }

    public void Dispose()
    {
        _vm.Dispose();
        _copy.Dispose();
        _culture.Dispose();
    }

    private FavoriteRowViewModel Row(string code) => _vm.Rows.Single(r => r.Code.Value == code);

    [Fact]
    public void RequestCreateAlert_RaisesWithRow()
    {
        FavoriteRowViewModel? requested = null;
        _vm.CreateAlertRequested += r => requested = r;

        Assert.True(_vm.RequestCreateAlert(Row("GBP")));

        Assert.Same(Row("GBP"), requested);
    }

    [Fact]
    public void RequestCreateAlert_EndsEditInProgress()
    {
        var usd = Row("USD");
        Assert.True(_vm.BeginEdit(usd));

        _vm.RequestCreateAlert(Row("GBP"));

        Assert.False(_vm.IsEditing);
    }

    [Fact]
    public void RequestCreateAlert_UnknownRow_False()
    {
        var stale = Row("GBP");
        _vm.Apply(Default(selected: "USD") with { Quotes = [Default().Quotes[0]] });
        bool raised = false;
        _vm.CreateAlertRequested += _ => raised = true;

        Assert.False(_vm.RequestCreateAlert(stale));
        Assert.False(raised);
    }

    [Fact]
    public void RequestCreateAlert_Null_Throws() =>
        Assert.Throws<ArgumentNullException>(() => _vm.RequestCreateAlert(null!));
}
