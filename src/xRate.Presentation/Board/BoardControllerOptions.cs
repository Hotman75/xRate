using System.Globalization;
using xRate.Core.Helpers;

namespace xRate.Presentation.Board;

/// <summary>Réglages de <see cref="BoardController"/> (textes et formatage injectés par l'app).</summary>
public sealed class BoardControllerOptions
{
    /// <summary>
    /// Formate le montant source calculé quand une ligne est épinglée (texte de la carte source et
    /// LastAmountText). Null = <see cref="DefaultFormatAmount"/> ; l'app peut brancher son AmountFormatter.
    /// </summary>
    public Func<double, string>? FormatAmount { get; init; }

    /// <summary>Erreur affichée quand le montant dépasse les limites (v1.1).</summary>
    public string AmountTooHighText { get; init; } = "Amount too high";

    /// <summary>Erreur affichée pour une division par zéro (« 10/0 »).</summary>
    public string DivisionByZeroText { get; init; } = "Can't divide by zero";

    /// <summary>Erreur affichée pour une expression illisible.</summary>
    public string InvalidExpressionText { get; init; } = "Invalid expression";

    /// <summary>Texte source quand aucun montant n'a été mémorisé.</summary>
    public string DefaultAmountText { get; init; } = "1";

    /// <summary>Horloge de la péremption des taux (<see cref="IBoardController.RefreshIfStaleAsync"/>) ; null = horloge système.</summary>
    public TimeProvider? TimeProvider { get; init; }

    /// <summary>Formatage par défaut, dans <see cref="UserCulture.Current"/>, sans séparateur de milliers.</summary>
    public static string DefaultFormatAmount(double value)
    {
        CultureInfo culture = UserCulture.Current;
        string format = value == 0 || Math.Abs(value) >= 1 ? "0.##" : "0.########";
        return value.ToString(format, culture);
    }
}
