namespace OpenPolytopia.Common;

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
