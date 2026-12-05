namespace xRate.Presentation.Launch;

/// <summary>Task of the taskbar Jump List: launch arguments (a command URI) and localized label.</summary>
/// <param name="Command">Command run by the task.</param>
/// <param name="Arguments">Launch arguments of the task (<c>xrate://compact</c>…; read by <see cref="ActivationParser.FromLaunchArguments"/>).</param>
/// <param name="Label">Text shown in the Jump List.</param>
public sealed record JumpListEntry(ActivationCommand Command, string Arguments, string Label);
