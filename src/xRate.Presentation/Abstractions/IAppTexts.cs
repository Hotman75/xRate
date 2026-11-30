using xRate.Core.Text;

namespace xRate.Presentation.Abstractions;

/// <summary>
/// Textes d'interface localisés (fichiers resw côté app). Contrat à compléter au fil des ViewModels.
/// Référence anglaise : <see cref="Text.EnglishAppTexts"/>.
/// </summary>
public interface IAppTexts
{
    /// <summary>Textes de la ligne de synchro et des badges (partagés avec le Core).</summary>
    ISyncTexts Sync { get; }

    /// <summary>"Copied" (confirmation after a copy).</summary>
    string Copied { get; }

    /// <summary>"Amount in {code}" (accessible name of an amount field).</summary>
    string AmountIn(string code);

    /// <summary>"{fromAmount} {fromCode} equals {toAmount} {toCode}" (announced when a row edit is validated).</summary>
    string AmountEquals(string fromAmount, string fromCode, string toAmount, string toCode);

    /// <summary>"Invalid amount" (row edit rejected).</summary>
    string InvalidAmount { get; }

    /// <summary>"Edit amount" (row context menu, shortcut F2).</summary>
    string EditAmount { get; }

    /// <summary>"Copy amount" (row context menu).</summary>
    string CopyAmount { get; }

    /// <summary>"Copy amount and code" (row context menu).</summary>
    string CopyAmountWithCode { get; }

    /// <summary>"Copy rate" (row context menu).</summary>
    string CopyRate { get; }
}
