namespace xRate.Presentation.Launch;

/// <summary>
/// Commands of the Jump List tasks: <c>xrate://compact</c>, <c>xrate://quick</c>, <c>xrate://clipboard</c>
/// (<see cref="ActivationCommand"/>). Read only from the arguments of a launch (<see cref="FromLaunchArguments"/>: a
/// Jump List task launches the app with arguments, never with a URI, so the task's argument is that URI; the query is
/// ignored). A protocol activation (<see cref="FromProtocol"/>) never carries a command: any web page can launch
/// <c>xrate://clipboard</c>, while launch arguments come from the Jump List. Targets are case-insensitive.
/// </summary>
public static partial class ActivationParser
{
    /// <summary>Protocol target of the compact window (<c>xrate://compact</c>).</summary>
    public const string CompactTarget = "compact";

    /// <summary>Protocol target of the "Quick convert" popup (<c>xrate://quick</c>).</summary>
    public const string QuickTarget = "quick";

    /// <summary>Protocol target of the clipboard conversion (<c>xrate://clipboard</c>).</summary>
    public const string ClipboardTarget = "clipboard";

    /// <summary>Longest launch arguments read (a task argument is a short URI).</summary>
    private const int MaxLaunchArgumentsLength = 2048;

    /// <summary><c>xrate://compact</c>, <c>xrate://quick</c> or <c>xrate://clipboard</c>; throws for <see cref="ActivationCommand.None"/>.</summary>
    public static Uri ToProtocolUri(ActivationCommand command) => new($"{Scheme}://{TargetOf(command)}");

    /// <summary>
    /// Command of the arguments of a launch activation (Jump List task): the first argument that is a command URI
    /// (<c>xrate://quick</c>, quotes allowed; the executable path may come first). Only commands are read here: a pair
    /// or alert URI on the command line gives <see cref="ActivationRequest.None"/>, like anything else.
    /// </summary>
    public static ActivationRequest FromLaunchArguments(string? arguments)
    {
        if (string.IsNullOrWhiteSpace(arguments) || arguments.Length > MaxLaunchArgumentsLength) return ActivationRequest.None;

        foreach (var raw in arguments.Split((char[]?)null, StringSplitOptions.RemoveEmptyEntries))
        {
            string token = raw.Trim('"', '\'');
            if (!token.StartsWith(Scheme + ":", StringComparison.OrdinalIgnoreCase)) continue;
            if (!Uri.TryCreate(token, UriKind.Absolute, out var uri)) continue;

            if (ProtocolTargetOf(uri) is { } target && CommandOfTarget(target) is var command and not ActivationCommand.None)
                return CommandRequest(command);
        }
        return ActivationRequest.None;
    }

    /// <summary>Command of a protocol target; <see cref="ActivationCommand.None"/> for any other target.</summary>
    private static ActivationCommand CommandOfTarget(string target)
    {
        if (string.Equals(target, CompactTarget, StringComparison.OrdinalIgnoreCase)) return ActivationCommand.CompactWindow;
        if (string.Equals(target, QuickTarget, StringComparison.OrdinalIgnoreCase)) return ActivationCommand.QuickConvert;
        if (string.Equals(target, ClipboardTarget, StringComparison.OrdinalIgnoreCase)) return ActivationCommand.ConvertClipboard;
        return ActivationCommand.None;
    }

    private static string TargetOf(ActivationCommand command) => command switch
    {
        ActivationCommand.CompactWindow => CompactTarget,
        ActivationCommand.QuickConvert => QuickTarget,
        ActivationCommand.ConvertClipboard => ClipboardTarget,
        _ => throw new ArgumentOutOfRangeException(nameof(command), command, null),
    };

    /// <summary>Request without a pair carrying <paramref name="command"/>.</summary>
    private static ActivationRequest CommandRequest(ActivationCommand command) =>
        ActivationRequest.None with { Command = command };
}
