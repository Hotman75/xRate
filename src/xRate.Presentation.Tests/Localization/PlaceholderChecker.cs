using System.Globalization;

namespace xRate.Presentation.Tests.Localization;

/// <summary>Analyse des espaces réservés <c>{n}</c> d'un modèle de texte (syntaxe de <c>string.Format</c>).</summary>
internal static class PlaceholderChecker
{
    /// <summary>Indices distincts des espaces réservés ; <paramref name="error"/> décrit une accolade mal formée.</summary>
    public static IReadOnlySet<int> Parse(string value, out string? error)
    {
        var indexes = new SortedSet<int>();
        error = null;
        var i = 0;
        while (i < value.Length)
        {
            var c = value[i];
            if (c == '{')
            {
                if (i + 1 < value.Length && value[i + 1] == '{')
                {
                    i += 2;
                    continue;
                }

                var close = value.IndexOf('}', i + 1);
                if (close < 0)
                {
                    error = $"'{{' non fermée à la position {i}";
                    return indexes;
                }

                var body = value.Substring(i + 1, close - i - 1);
                var end = body.IndexOfAny([',', ':']);
                var number = end < 0 ? body : body[..end];
                if (number.Length == 0 || !number.All(char.IsAsciiDigit) || body.Contains('{'))
                {
                    error = $"espace réservé invalide '{{{body}}}' à la position {i}";
                    return indexes;
                }

                indexes.Add(int.Parse(number, CultureInfo.InvariantCulture));
                i = close + 1;
            }
            else if (c == '}')
            {
                if (i + 1 < value.Length && value[i + 1] == '}')
                {
                    i += 2;
                    continue;
                }

                error = $"'}}' isolée à la position {i}";
                return indexes;
            }
            else
            {
                i++;
            }
        }

        return indexes;
    }

    /// <summary>Appelle <c>string.Format</c> avec des arguments factices ; renvoie le message d'exception ou null.</summary>
    public static string? TryFormat(string value, IReadOnlySet<int> indexes)
    {
        var args = new object[indexes.Count == 0 ? 0 : indexes.Max() + 1];
        for (var n = 0; n < args.Length; n++)
        {
            args[n] = "x" + n.ToString(CultureInfo.InvariantCulture);
        }

        try
        {
            _ = string.Format(CultureInfo.InvariantCulture, value, args);
            return null;
        }
        catch (FormatException ex)
        {
            return ex.Message;
        }
    }
}
