namespace OpenPolytopia;

using System.Collections.Generic;
using System.Linq;
using Godot;
using OpenPolytopia.Common;
using OpenPolytopia.Common.Gameplay;

/// <summary>The parts of a centipede, as far as somebody can tell who only sees them on the board: every one of them hangs from the one in front of it.</summary>
public static class CentipedeParts {
  /// <summary>The part that a segment hangs from; null for whoever walks on its own.</summary>
  public static Vector2I? FrontOf(this ClientGameState state, Vector2I pos) {
    if (!state.IsInside(pos) || !state.Troops[pos].IsValid() || state.GetTroopNote(pos) is not { Dragged: true } note) return null;
    var front = pos + note.Facing;
    return state.IsInside(front) && state.Troops[front] is { Type: TroopType.Centipede or TroopType.Segment } ahead && ahead.IsValid() && ahead.Player == state.Troops[pos].Player &&
           state.GetTroopNote(front).Tail == note.Tail + 1 ? front : null;
  }

  /// <summary>The part that decides for all the others.</summary>
  public static Vector2I HeadOf(this ClientGameState state, Vector2I pos) {
    while (state.FrontOf(pos) is { } front) pos = front;
    return pos;
  }

  /// <summary>All of them from the one on a tile to the end of its tail; any other unit is alone.</summary>
  public static List<Vector2I> BodyFrom(this ClientGameState state, Vector2I pos) {
    List<Vector2I> parts = [pos];
    while (state.NeighborsOf(parts[^1]).Where(next => !parts.Contains(next) && state.FrontOf(next) == parts[^1]).Cast<Vector2I?>().FirstOrDefault() is { } next) parts.Add(next);
    return parts;
  }
}
