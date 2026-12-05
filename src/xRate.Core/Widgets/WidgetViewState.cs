using System.Globalization;

namespace xRate.Core.Widgets;

/// <summary>
/// What one pinned widget shows beyond the shared preferences: index of the favorite of the small card
/// (<see cref="PairIndex"/>, "Next" button) and its direction (<see cref="Inverted"/>, "Swap" button: 1 favorite = x source
/// instead of 1 source = x favorite). Kept by the Widgets host in <c>WidgetUpdateRequestOptions.CustomState</c>
/// (read back from <c>WidgetInfo.CustomState</c> after a restart) as a short text: <c>pair=2;inverted=1</c>.
/// <see cref="Default"/> (first favorite, not inverted) is the card shown before these buttons existed.
/// </summary>
/// <param name="PairIndex">Index of the favorite shown by the small card (0 = first); wrapped by the favorites count.</param>
/// <param name="Inverted">True to show 1 favorite = x source.</param>
public readonly record struct WidgetViewState(int PairIndex, bool Inverted)
{
    /// <summary>Largest index kept (anything above is read as 0): the favorites list is far shorter.</summary>
    public const int MaxPairIndex = 999;

    /// <summary>Longest custom state read (anything longer is ignored).</summary>
    private const int MaxTextLength = 100;

    private const string PairKey = "pair";
    private const string InvertedKey = "inverted";

    /// <summary>First favorite, source → favorite (the card before per-widget state).</summary>
    public static WidgetViewState Default { get; } = new(0, false);

    /// <summary>Index of the favorite to show among <paramref name="favoriteCount"/> favorites (0 when there is none).</summary>
    public int EffectiveIndex(int favoriteCount) =>
        favoriteCount <= 0 ? 0 : Math.Clamp(PairIndex, 0, MaxPairIndex) % favoriteCount;

    /// <summary>Same favorite, other direction.</summary>
    public WidgetViewState Swapped() => this with { Inverted = !Inverted };

    /// <summary>
    /// Next favorite among <paramref name="favoriteCount"/> (back to the first after the last), same direction;
    /// when the count is unknown (≤ 0), the index is just incremented (wrapped later by <see cref="EffectiveIndex"/>).
    /// </summary>
    public WidgetViewState Next(int favoriteCount)
    {
        int next = favoriteCount > 0
            ? (EffectiveIndex(favoriteCount) + 1) % favoriteCount
            : Math.Clamp(PairIndex, 0, MaxPairIndex) + 1;
        return this with { PairIndex = next > MaxPairIndex ? 0 : next };
    }

    /// <summary>Text kept as the widget custom state: <c>pair=2;inverted=1</c> (invariant).</summary>
    public string ToText() => string.Create(
        CultureInfo.InvariantCulture,
        $"{PairKey}={Math.Clamp(PairIndex, 0, MaxPairIndex)};{InvertedKey}={(Inverted ? 1 : 0)}");

    /// <summary>
    /// State of <paramref name="text"/> (<see cref="ToText"/> format; keys case-insensitive, any order, unknown keys
    /// ignored); <see cref="Default"/> for null, empty or unreadable text. A field missing or invalid keeps its default.
    /// </summary>
    public static WidgetViewState Parse(string? text) => TryParse(text, out var state) ? state : Default;

    /// <summary>False for null, empty or text without any valid known key (state = <see cref="Default"/>).</summary>
    public static bool TryParse(string? text, out WidgetViewState state)
    {
        state = Default;
        if (string.IsNullOrWhiteSpace(text) || text.Length > MaxTextLength) return false;

        bool any = false;
        int index = 0;
        bool inverted = false;
        foreach (var part in text.Split(';', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries))
        {
            int equals = part.IndexOf('=');
            if (equals <= 0) continue;
            string key = part[..equals].Trim();
            string value = part[(equals + 1)..].Trim();

            if (string.Equals(key, PairKey, StringComparison.OrdinalIgnoreCase))
            {
                if (int.TryParse(value, NumberStyles.None, CultureInfo.InvariantCulture, out int parsed) && parsed <= MaxPairIndex)
                {
                    index = parsed;
                    any = true;
                }
            }
            else if (string.Equals(key, InvertedKey, StringComparison.OrdinalIgnoreCase))
            {
                if (value == "1" || string.Equals(value, "true", StringComparison.OrdinalIgnoreCase))
                {
                    inverted = true;
                    any = true;
                }
                else if (value == "0" || string.Equals(value, "false", StringComparison.OrdinalIgnoreCase))
                {
                    any = true;
                }
            }
        }

        if (!any) return false;
        state = new WidgetViewState(index, inverted);
        return true;
    }
}
