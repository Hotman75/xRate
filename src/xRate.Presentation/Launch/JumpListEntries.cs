using xRate.Presentation.Abstractions;

namespace xRate.Presentation.Launch;

/// <summary>
/// Tasks of the taskbar Jump List, in display order: "Compact window", "Quick convert", "Convert clipboard". A Jump List
/// task launches the app with arguments (never a URI), so each one carries its command URI as arguments: the launch
/// goes through the usual single-instance redirection and is read like <c>xrate://…</c>.
/// </summary>
public static class JumpListEntries
{
    /// <summary>Commands of the tasks, in display order.</summary>
    public static IReadOnlyList<ActivationCommand> Commands { get; } =
    [
        ActivationCommand.CompactWindow,
        ActivationCommand.QuickConvert,
        ActivationCommand.ConvertClipboard,
    ];

    /// <summary>The tasks with the labels of <paramref name="texts"/>.</summary>
    public static IReadOnlyList<JumpListEntry> Build(IAppTexts texts)
    {
        ArgumentNullException.ThrowIfNull(texts);
        var entries = new List<JumpListEntry>(Commands.Count);
        foreach (var command in Commands)
        {
            entries.Add(new JumpListEntry(command, ActivationParser.ToProtocolUri(command).OriginalString, LabelOf(command, texts)));
        }
        return entries;
    }

    private static string LabelOf(ActivationCommand command, IAppTexts texts) => command switch
    {
        ActivationCommand.CompactWindow => texts.JumpListCompactWindow,
        ActivationCommand.QuickConvert => texts.JumpListQuickConvert,
        ActivationCommand.ConvertClipboard => texts.JumpListConvertClipboard,
        _ => throw new ArgumentOutOfRangeException(nameof(command), command, null),
    };
}
