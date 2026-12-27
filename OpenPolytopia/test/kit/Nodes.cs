namespace OpenPolytopia;

using System.Collections.Generic;
using System.Linq;
using Godot;

/// <summary>Finds things like somebody who sits in front of the screen, and touches them.</summary>
internal static class Nodes {
  /// <summary>Everything of one kind that is there, in the order in which it's drawn.</summary>
  public static List<T> All<T>(Node root) where T : Node {
    var found = new List<T>();
    void Look(Node node) {
      if (node is T match) found.Add(match);
      foreach (var child in node.GetChildren()) Look(child);
    }
    Look(root);
    return found;
  }

  /// <summary>Everything that can be read.</summary>
  public static List<string> Texts(Node root) => [.. All<Label>(root).Where(label => label.IsVisibleInTree()).Select(label => label.Text)];

  public static void Press(BaseButton button) => button.EmitSignal(BaseButton.SignalName.Pressed);
}
