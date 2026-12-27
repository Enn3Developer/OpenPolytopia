namespace OpenPolytopia;

using System.Collections.Generic;
using Godot;

/// <summary>The rooms of the game, and how to walk from one into the next.</summary>
internal static class Scenes {
  public const string START = "res://src/Screens/StartScreen.tscn", LOBBY = "res://src/Screens/LobbyScreen.tscn", MATCH = "res://src/Screens/MatchScreen.tscn";

  /// <summary>Every one of them has to be in every version, or nobody gets anywhere.</summary>
  public static IReadOnlyList<string> All { get; } = [START, LOBBY, MATCH];

  /// <summary>Leaves this one, with everything that is in it, for another one.</summary>
  public static void GoTo(this Node here, string scene) => here.GetTree().ChangeSceneToFile(scene);
}
