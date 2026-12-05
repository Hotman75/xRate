// Lists the icons the Command Palette extension ships, from the xRate.Core tables, as tab-separated lines read by
// Render-ExtIcons.ps1 (file-based app: dotnet run tools/assets/IconCatalog.cs).
//   round <TAB> flag <TAB> codes             one line per distinct flag of CurrencyMapper.FlaggedCodes (codes: comma-separated)
//   token <TAB> code <TAB> kind <TAB> label <TAB> fill <TAB> highlight <TAB> shade <TAB> labelColor <TAB> gradient <TAB> labelScale
//                                            one line per catalog code without a flag (metals, cryptos, XDR...)
// Colors are #RRGGBB; gradient is 1 for the metals; labelScale is the label font size relative to the diameter.
// The first line ("gradient <TAB> centerX <TAB> centerY <TAB> radius <TAB> midOffset") gives the metal gradient geometry.
#:project ../../src/xRate.Core/xRate.Core.csproj
#:property TargetFramework=net10.0-windows10.0.26100.0
#:property PublishAot=false

using System.Globalization;
using System.Text;
using xRate.Core.Currencies;
using xRate.Core.Helpers;

Console.OutputEncoding = new UTF8Encoding(false);
CultureInfo inv = CultureInfo.InvariantCulture;
static string Hex(uint rgb) => "#" + rgb.ToString("X6", CultureInfo.InvariantCulture);

Console.WriteLine(string.Join('\t', "gradient",
    FlagTokenTable.GradientCenterX.ToString(inv), FlagTokenTable.GradientCenterY.ToString(inv),
    FlagTokenTable.GradientRadius.ToString(inv), FlagTokenTable.GradientMidOffset.ToString(inv)));

foreach (var group in CurrencyMapper.FlaggedCodes
             .GroupBy(code => CurrencyMapper.GetFlagCode(code)!, StringComparer.OrdinalIgnoreCase)
             .OrderBy(group => group.Key, StringComparer.Ordinal))
{
    Console.WriteLine("round\t" + group.Key + "\t" + string.Join(',', group.Order(StringComparer.Ordinal)));
}

foreach (string code in CurrencyMapper.SupportedCurrencies
             .Select(item => item.IsoCode.ToUpperInvariant())
             .Where(code => CurrencyMapper.GetFlagCode(code) is null)
             .Distinct(StringComparer.Ordinal)
             .Order(StringComparer.Ordinal))
{
    CurrencyTokenKind kind = FlagTokenTable.GetKind(code);
    FlagTokenStyle style = FlagTokenTable.GetStyle(kind);
    string label = FlagTokenTable.GetLabel(code);
    Console.WriteLine(string.Join('\t', "token", code, kind.ToString(), label,
        Hex(style.Fill), Hex(style.Highlight), Hex(style.Shade), Hex(style.Label),
        style.IsGradient ? "1" : "0", FlagTokenTable.LabelScale(label.Length).ToString(inv)));
}
