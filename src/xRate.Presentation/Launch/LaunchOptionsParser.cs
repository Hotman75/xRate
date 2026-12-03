using System.Globalization;
using xRate.Core.History;
using xRate.Core.Hosting;
using xRate.Core.Settings;

namespace xRate.Presentation.Launch;

/// <summary>
/// Lit les options de lancement depuis la ligne de commande et la variable d'environnement XRATE_DEMO.
/// <list type="bullet">
/// <item><c>--demo</c> : mode démo ; <c>--lang=fr</c> ; <c>--theme=light|dark|system</c> ;
/// <c>--size=440x744</c> (largeur x hauteur) ; <c>--screen=main|compact|welcome</c>.</item>
/// <item>Phase 9, profil de démo (PHASE9.md §12.1) : <c>--source=USD</c> ; <c>--amount=1250</c> ; <c>--favorites=EUR,GBP</c> ;
/// <c>--selected=EUR</c> ; <c>--range=week|month|3m|year|5y|max</c> ; <c>--samples</c> (drapeau) ; phase 11 : <c>--compare=GBP,JPY</c>
/// (favorites comparées à la sélection, mode Comparer du graphique). Ignorées hors démo
/// (<see cref="LaunchOptions.Profile"/> null) ; valeur invalide : graine de démo pour cette option (<see cref="DemoProfile.Create"/>).</item>
/// <item>Préfixe <c>--</c> ou <c>-</c>, casse indifférente ; arguments inconnus ou valeurs invalides ignorés.</item>
/// <item>XRATE_DEMO : « 1 » / « true » active la démo ; tout autre contenu non vide (« --lang=ja --size=440x744 »,
/// même format) l'active aussi et fournit ses options. « 0 » / « false » / vide : aucun effet.
/// Les arguments de la ligne de commande l'emportent sur ceux de la variable.</item>
/// <item>Jamais de démo par une URI : si un argument commence par « xrate: » ou « ----ms-protocol: » (activation par protocole),
/// toute la ligne de commande est ignorée (seule la variable, locale, peut activer la démo).</item>
/// </list>
/// </summary>
public static class LaunchOptionsParser
{
    /// <summary>Nom de la variable d'environnement de la démo.</summary>
    public const string DemoEnvironmentVariable = "XRATE_DEMO";

    /// <summary>Plus petite dimension acceptée par <c>--size</c> (pixels logiques).</summary>
    public const int MinSize = 100;

    /// <summary>Plus grande dimension acceptée par <c>--size</c> (pixels logiques).</summary>
    public const int MaxSize = 10000;

    private const string ProtocolPrefix = "xrate:";

    // Packaged protocol activation: Windows passes « ----ms-protocol:xrate://… » on the command line.
    private const string MsProtocolPrefix = "----ms-protocol:";

    /// <summary>Options de <paramref name="args"/> et de <paramref name="envXrateDemo"/> (contenu de XRATE_DEMO, ou null).</summary>
    public static LaunchOptions Parse(IReadOnlyList<string>? args, string? envXrateDemo)
    {
        var builder = new Builder();

        if (!string.IsNullOrWhiteSpace(envXrateDemo))
        {
            string env = envXrateDemo.Trim();
            if (IsTrue(env))
            {
                builder.Demo = true;
            }
            else if (!IsFalse(env))
            {
                builder.Demo = true;
                foreach (var token in env.Split((char[]?)null, StringSplitOptions.RemoveEmptyEntries)) builder.Apply(token);
            }
        }

        if (args is not null && !IsProtocolActivation(args))
        {
            foreach (var arg in args) builder.Apply(arg);
        }

        return builder.Build();
    }

    private static bool IsProtocolActivation(IReadOnlyList<string> args)
    {
        foreach (var arg in args)
        {
            if (arg is null) continue;
            string trimmed = arg.TrimStart();
            if (trimmed.StartsWith(ProtocolPrefix, StringComparison.OrdinalIgnoreCase)
                || trimmed.StartsWith(MsProtocolPrefix, StringComparison.OrdinalIgnoreCase)) return true;
        }
        return false;
    }

    private static bool IsTrue(string value) =>
        value == "1" || string.Equals(value, "true", StringComparison.OrdinalIgnoreCase);

    private static bool IsFalse(string value) =>
        value == "0" || string.Equals(value, "false", StringComparison.OrdinalIgnoreCase);

    /// <summary>« fr », « pt-BR », « zh-Hans » : lettres, chiffres et tirets, sous-étiquettes de 1 à 8 caractères.</summary>
    internal static bool IsValidLanguageTag(string value)
    {
        if (value.Length is < 2 or > 35) return false;
        var parts = value.Split('-');
        if (parts[0].Length is < 2 or > 8 || !parts[0].All(char.IsAsciiLetter)) return false;
        foreach (var part in parts)
        {
            if (part.Length is < 1 or > 8 || !part.All(char.IsAsciiLetterOrDigit)) return false;
        }
        return true;
    }

    internal static bool TryParseSize(string value, out int width, out int height)
    {
        width = height = 0;
        int separator = value.IndexOfAny(['x', 'X', '×']);
        if (separator <= 0 || separator == value.Length - 1) return false;

        return TryParseDimension(value[..separator], out width)
            && TryParseDimension(value[(separator + 1)..], out height);
    }

    private static bool TryParseDimension(string text, out int value) =>
        int.TryParse(text, NumberStyles.None, CultureInfo.InvariantCulture, out value)
        && value is >= MinSize and <= MaxSize;

    private sealed class Builder
    {
        public bool Demo;
        private string? _language;
        private AppTheme? _theme;
        private int? _width;
        private int? _height;
        private DemoScreen _screen = DemoScreen.Main;
        private string? _source;
        private double? _amount;
        private IReadOnlyList<string>? _favorites;
        private string? _selected;
        private HistoryRange? _range;
        private bool _samples;
        private IReadOnlyList<string>? _compare;

        public void Apply(string? raw)
        {
            if (string.IsNullOrWhiteSpace(raw)) return;
            string arg = raw.Trim();
            if (arg.StartsWith("--", StringComparison.Ordinal)) arg = arg[2..];
            else if (arg.StartsWith('-')) arg = arg[1..];
            else return;

            int equals = arg.IndexOf('=');
            string name = equals < 0 ? arg : arg[..equals];
            string? value = equals < 0 ? null : arg[(equals + 1)..].Trim().Trim('"');

            switch (name.ToLowerInvariant())
            {
                case "demo" when value is null:
                    Demo = true;
                    break;
                case "lang" when value is not null && IsValidLanguageTag(value):
                    _language = value;
                    break;
                case "theme" when value is not null && TryParseTheme(value, out var theme):
                    _theme = theme;
                    break;
                case "size" when value is not null && TryParseSize(value, out int width, out int height):
                    _width = width;
                    _height = height;
                    break;
                case "screen" when value is not null && TryParseScreen(value, out var screen):
                    _screen = screen;
                    break;
                // Phase 9 demo profile (PHASE9.md §12.1): syntax checked here, dependencies in DemoProfile.Create.
                case "source" when DemoProfile.TryParseSource(value, out var source):
                    _source = source;
                    break;
                case "amount" when DemoProfile.TryParseAmount(value, out double amount):
                    _amount = amount;
                    break;
                case "favorites" when DemoProfile.TryParseFavorites(value, out var favorites):
                    _favorites = favorites;
                    break;
                case "selected" when DemoProfile.TryParseSelected(value, out var selected):
                    _selected = selected;
                    break;
                case "range" when DemoProfile.TryParseRange(value, out var range):
                    _range = range;
                    break;
                case "compare" when DemoProfile.TryParseCompare(value, out var compare):
                    _compare = compare;
                    break;
                case "samples" when value is null:
                    _samples = true;
                    break;
            }
        }

        public LaunchOptions Build() => new(Demo, _language, _theme, _width, _height, _screen) { Profile = BuildProfile() };

        /// <summary>Null outside the demo (options ignored) and without any profile option (fixed seed).</summary>
        private DemoProfile? BuildProfile()
        {
            if (!Demo) return null;
            if (_source is null && _amount is null && _favorites is null && _selected is null && _range is null && !_samples
                && _compare is null)
                return null;
            return DemoProfile.Create(_source, _amount, _favorites, _selected, _range, _samples, _compare);
        }

        private static bool TryParseTheme(string value, out AppTheme theme)
        {
            switch (value.ToLowerInvariant())
            {
                case "light": theme = AppTheme.Light; return true;
                case "dark": theme = AppTheme.Dark; return true;
                case "system": theme = AppTheme.System; return true;
                default: theme = default; return false;
            }
        }

        private static bool TryParseScreen(string value, out DemoScreen screen)
        {
            switch (value.ToLowerInvariant())
            {
                case "main": screen = DemoScreen.Main; return true;
                case "compact": screen = DemoScreen.Compact; return true;
                case "welcome": screen = DemoScreen.Welcome; return true;
                default: screen = default; return false;
            }
        }
    }
}
