using System.Globalization;

namespace xRate.Core.Parsing;

/// <summary>Culture-aware number parsing ("1 234,5" in fr-FR, "1,234.5" in en-US).</summary>
public interface INumberParser
{
    bool TryParse(string text, CultureInfo culture, out double value);
}
