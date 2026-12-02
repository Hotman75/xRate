using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using xRate.Core.Helpers;
using xRate.Presentation.Board;

namespace xRate.App.Views;

/// <summary>
/// Breakdown of a multi-currency total (phase 7b §2.7, T22): « 100 USD + 50 GBP = 151.20 EUR ». Bind
/// <see cref="Query"/> to BoardState.Query; hidden while it is null. Text built by <see cref="TotalBreakdownText"/>.
/// </summary>
public sealed partial class TotalBreakdown : UserControl
{
    /// <summary>Identifies the <see cref="Query"/> dependency property.</summary>
    public static readonly DependencyProperty QueryProperty = DependencyProperty.Register(
        nameof(Query), typeof(BoardQuerySummary), typeof(TotalBreakdown),
        new PropertyMetadata(null, (d, _) => ((TotalBreakdown)d).UpdateVisibility()));

    public TotalBreakdown()
    {
        InitializeComponent();
    }

    /// <summary>Multi-currency query of the board (BoardState.Query); null hides the breakdown.</summary>
    public BoardQuerySummary? Query
    {
        get => (BoardQuerySummary?)GetValue(QueryProperty);
        set => SetValue(QueryProperty, value);
    }

    private void UpdateVisibility() =>
        Visibility = Query is { Terms.Count: > 0 } ? Visibility.Visible : Visibility.Collapsed;

    internal static string TextOf(BoardQuerySummary? query) => TotalBreakdownText.Format(query, UserCulture.Current);
}
