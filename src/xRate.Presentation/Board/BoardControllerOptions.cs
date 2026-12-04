using System.Globalization;
using xRate.Core.Helpers;
using xRate.Presentation.Conversions;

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

    /// <summary>Phase 7b : erreur d'une clause de date illisible (« … on 2024-13-45 »).</summary>
    public string InvalidDateText { get; init; } = "Invalid date";

    /// <summary>Phase 7b : erreur d'une date future (saisie ou <see cref="IBoardController.SetAsOf"/>).</summary>
    public string DateInFutureText { get; init; } = "Date is in the future";

    /// <summary>Phase 7b : erreur d'une date antérieure au 4 janvier 1999.</summary>
    public string NoRatesBeforeText { get; init; } = "No rates before Jan 4, 1999";

    /// <summary>
    /// Phase 7b : « No rate for {code} on {date} » (<see cref="BoardRateContext.DatedError"/>) ; null = <see cref="DefaultNoRateForOn"/>.
    /// Arguments : code de la devise, date formatée par <see cref="FormatDate"/>.
    /// </summary>
    public Func<string, string, string>? NoRateForOnText { get; init; }

    /// <summary>Phase 7b : dates des messages (« Mar 1, 2024 ») ; null = <see cref="DefaultFormatDate"/>.</summary>
    public Func<DateOnly, string>? FormatDate { get; init; }

    /// <summary>« No rate for {code} on {date} » en anglais.</summary>
    public static string DefaultNoRateForOn(string code, string date) => $"No rate for {code} on {date}";

    /// <summary>Date dans <see cref="UserCulture.Current"/> (« Mar 1, 2024 », <see cref="ConversionDateFormatter.LongDate"/>).</summary>
    public static string DefaultFormatDate(DateOnly date) => ConversionDateFormatter.LongDate(date, UserCulture.Current);

    /// <summary>Formatage par défaut, dans <see cref="UserCulture.Current"/>, sans séparateur de milliers.</summary>
    public static string DefaultFormatAmount(double value)
    {
        CultureInfo culture = UserCulture.Current;
        string format = value == 0 || Math.Abs(value) >= 1 ? "0.##" : "0.########";
        return value.ToString(format, culture);
    }
}
