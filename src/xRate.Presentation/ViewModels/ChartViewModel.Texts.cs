using System.Globalization;
using CommunityToolkit.Mvvm.ComponentModel;
using xRate.Core.Charting;
using xRate.Core.Helpers;
using xRate.Core.History;
using xRate.Presentation.Formatting;

namespace xRate.Presentation.ViewModels;

/// <summary>
/// Textes de la carte du graphe (ChartTextFormatter, culture de l'utilisateur). Mise à jour ciblée :
/// <list type="bullet">
/// <item>nouvelle géométrie (<see cref="RebuildLayout"/>) : tous les textes, dont <see cref="AxisLabels"/> ;</item>
/// <item>tableau republié, même paire (chaque frappe) : taux courant et résumé accessible seulement ;</item>
/// <item>nouvelle plage : rien tant que sa série n'est pas affichée ; les textes suivent la plage de la série
/// affichée (<c>_seriesRange</c>), pas <see cref="Range"/>.</item>
/// </list>
/// </summary>
public sealed partial class ChartViewModel
{
    /// <summary>Taux courant de la paire : celui du tableau, sinon le dernier point de la série ; null si inconnu.</summary>
    [ObservableProperty]
    public partial double? CurrentRate { get; private set; }

    /// <summary>"EUR → USD" ; vide sans favorite.</summary>
    [ObservableProperty]
    public partial string PairText { get; private set; }

    /// <summary>Taux courant ("1,0969") ; "—" si inconnu.</summary>
    [ObservableProperty]
    public partial string RateText { get; private set; }

    /// <summary>Pastille de variation sur la plage ("+0,40 %") ; vide sans tendance.</summary>
    [ObservableProperty]
    public partial string TrendText { get; private set; }

    /// <summary>Libellés de l'axe des dates selon la plage, avec leur position.</summary>
    [ObservableProperty]
    public partial IReadOnlyList<ChartAxisLabel> AxisLabels { get; private set; }

    /// <summary>Bulle de lecture ("12 nov. · 1,0942") ; vide hors lecture.</summary>
    [ObservableProperty]
    public partial string HoverText { get; private set; }

    /// <summary>Nom accessible du graphe ("EUR to USD history chart") ; vide sans favorite.</summary>
    [ObservableProperty]
    public partial string AccessibleName { get; private set; }

    /// <summary>Résumé accessible (nom, plage, taux, variation) ; vide sans favorite.</summary>
    [ObservableProperty]
    public partial string AccessibleSummary { get; private set; }

    /// <summary>Recalcule tous les textes affichés (paire, taux, pastille, axe, bulle, accessibilité).</summary>
    private void RefreshTexts()
    {
        var culture = UserCulture.Current;
        CurrentRate = ResolveCurrentRate();

        if (Quote is { } quote)
        {
            PairText = ChartTextFormatter.Pair(Base, quote);
            AccessibleName = _texts.HistoryChartName(Base.Value, quote.Value);
        }
        else
        {
            PairText = string.Empty;
            AccessibleName = string.Empty;
        }

        RefreshSummary(culture);
        RateText = ChartTextFormatter.Rate(CurrentRate, culture);
        TrendText = ChartTextFormatter.TrendPill(Trend, culture);
        AxisLabels = ChartTextFormatter.AxisLabels(Layout.DateTicks, _seriesRange, culture);
        HoverText = ChartTextFormatter.Hover(Hover, _seriesRange, culture);
    }

    /// <summary>Même paire, tableau republié : seuls le taux courant et le résumé accessible peuvent changer.</summary>
    private void RefreshRateTexts()
    {
        var culture = UserCulture.Current;
        CurrentRate = ResolveCurrentRate();
        RateText = ChartTextFormatter.Rate(CurrentRate, culture);
        RefreshSummary(culture);
    }

    /// <summary>Résumé accessible (dépend de la paire, de la plage, du taux et de la tendance).</summary>
    private void RefreshSummary(CultureInfo culture)
    {
        AccessibleSummary = Quote is { } quote
            ? ChartTextFormatter.AccessibleSummary(_texts, Base, quote, _seriesRange, CurrentRate, Trend, culture)
            : string.Empty;
    }

    /// <summary>
    /// Taux de marché du tableau pour la favorite affichée (jamais le taux ajusté par les frais ou un taux perso :
    /// le graphe montre le marché), sinon dernier point de la série de la paire.
    /// </summary>
    private double? ResolveCurrentRate()
    {
        if (Quote is not { } quote) return null;
        foreach (var q in _board.State.Quotes)
        {
            if (q.Currency.Code == quote && q.MarketRate is { } rate && double.IsFinite(rate)) return rate;
        }
        return Series is { Points.Count: > 0 } series && series.Base == Base && series.Quote == quote
            ? series.Points[^1].Rate
            : null;
    }

    partial void OnHoverChanged(ChartHit? value)
    {
        if (value is null) _hoverAtRest = false; // plus de lecture : plus de lecture « au repos » non plus

        // Pendant la construction, _texts n'est pas encore affecté (Layout initial).
        if (_texts is not null) HoverText = ChartTextFormatter.Hover(value, _seriesRange, UserCulture.Current);
    }

    // Pas de réaction au changement de Range : graduations, bulle, tendance et résumé décrivent la série affichée
    // (_seriesRange) et ne changent qu'avec elle, dans RebuildLayout.
}
