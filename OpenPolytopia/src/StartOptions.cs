namespace OpenPolytopia;

using System;
using System.Linq;
using Godot;

/// <summary>What the game was told when it was started: after a <c>--</c> on the command line, or by the environment.</summary>
internal static class StartOptions {
  public static bool Has(string option) => OS.GetCmdlineUserArgs().Contains(option);

  /// <summary>What stands behind an option.</summary>
  /// <param name="option">Like <c>--clock</c>, for <c>--clock=22:30</c>.</param>
  /// <param name="variable">Who says it when the command line doesn't.</param>
  public static string? ValueOf(string option, string? variable = null) {
    var said = OS.GetCmdlineUserArgs().FirstOrDefault(argument => argument.StartsWith($"{option}=", StringComparison.Ordinal));
    if (said != null) return said[(option.Length + 1)..];
    return variable != null && OS.GetEnvironment(variable) is var value && !string.IsNullOrWhiteSpace(value) ? value : null;
  }
}
