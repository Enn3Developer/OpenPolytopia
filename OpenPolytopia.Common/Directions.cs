namespace OpenPolytopia.Common;

using System;
using System.Collections.Generic;
using Godot;

public enum Direction { Up, Down, Left, Right, UpLeft, UpRight, DownLeft, DownRight }

public static class WrapperDirection {
  public static readonly Vector2I[] Directions = [
    new(0, -1), new(0, 1), new(-1, 0), new(1, 0),
    new(-1, -1), new(1, -1), new(-1, 1), new(1, 1),
  ];

  public static Vector2I ToVector2I(this Direction direction) => Directions[(int)direction];

  public static readonly Vector2I[] Horizontal = [Direction.Left.ToVector2I(), Direction.Right.ToVector2I()];
  public static readonly Vector2I[] Vertical = [Direction.Up.ToVector2I(), Direction.Down.ToVector2I()];
}

/// <summary>The eight ways a unit can look.</summary>
public static class Compass {
  private const double EIGHTH = Math.PI / 4;

  /// <summary>Clockwise, from the north of the map.</summary>
  public static readonly Vector2I[] Points = [
    new(0, -1), new(1, -1), new(1, 0), new(1, 1), new(0, 1), new(-1, 1), new(-1, 0), new(-1, -1),
  ];

  /// <summary>The way that leads best from a tile to another; zero when they are the same.</summary>
  public static Vector2I Towards(Vector2I from, Vector2I to) {
    var way = to - from;
    return way == Vector2I.Zero ? way : Turn((int)Math.Round(Math.Atan2(way.X, -way.Y) / EIGHTH));
  }

  /// <summary>The way to the middle of a square map; zero in the very middle.</summary>
  public static Vector2I TowardsCenter(Vector2I from, uint size) =>
    Towards(from * 2, new Vector2I((int)size - 1, (int)size - 1));

  /// <summary>
  /// A way, then the others: one step further to the left and to the right each time, until only the way back is left.
  /// </summary>
  public static IEnumerable<Vector2I> FanOut(Vector2I way) {
    var first = Array.IndexOf(Points, way);
    yield return Turn(first);
    for (var step = 1; step < Points.Length / 2; step++) {
      yield return Turn(first - step);
      yield return Turn(first + step);
    }
    yield return Turn(first + (Points.Length / 2));
  }

  private static Vector2I Turn(int eighths) => Points[(eighths + (2 * Points.Length)) % Points.Length];
}
