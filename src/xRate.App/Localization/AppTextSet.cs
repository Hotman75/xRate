using xRate.Core.Text;
using xRate.Core.Widgets;
using xRate.Presentation.Abstractions;

namespace xRate.App.Localization;

/// <summary>Localized texts of a process (phase 8, T6): interface, sync row and widget card, from one string source.</summary>
/// <param name="App">Interface texts (<c>ResourceAppTexts</c>, or <c>EnglishAppTexts</c> on failure).</param>
/// <param name="Sync">Sync row texts (same keys as <c>App.Sync</c>).</param>
/// <param name="Widget">Widget card texts, for <c>CoreServicesOptions.WidgetTexts</c>.</param>
public sealed record AppTextSet(IAppTexts App, ISyncTexts Sync, WidgetTexts Widget);
