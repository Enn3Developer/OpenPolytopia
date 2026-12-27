using System.Numerics;

namespace ModelForge.Check;

/// <summary>
/// Looks at triangles from one side, without any perspective, as the camera of the game does. For every point of the picture it remembers the two
/// closest faces that look this way, and the closest one that looks away: the game doesn't draw those, so where one of them comes first there is a
/// hole.
/// </summary>
public sealed class Eye {
  /// <summary>Corners are moved to the closest of so many places in a point, as graphics cards do: then no gaps can open between neighbors.</summary>
  private const int FINE = 256;

  /// <summary>What there is in a point of the picture: how far away the closest face is, the one behind it, and the closest one that looks away.</summary>
  public struct Sight {
    public float First, Second, Hidden;
    /// <summary>Which faces they are, or -1.</summary>
    public int FirstFace, SecondFace, HiddenFace;
  }

  private static readonly Sight _nothing = new() {
    First = float.PositiveInfinity, Second = float.PositiveInfinity, Hidden = float.PositiveInfinity, FirstFace = -1, SecondFace = -1, HiddenFace = -1,
  };

  public int Wide { get; private set; }
  public int High { get; private set; }
  /// <summary>How large a point is.</summary>
  public float Size { get; private set; }
  /// <summary>To the right, up, and into the picture.</summary>
  public Vector3 Right { get; private set; }
  public Vector3 Up { get; private set; }
  public Vector3 Way { get; private set; }
  /// <summary>The picture, row after row from below. There is always an empty line around it.</summary>
  public ReadOnlySpan<Sight> Picture => _picture.AsSpan(0, Wide * High);

  private Sight[] _picture = [];
  /// <summary>Every corner as it is seen: how far to the right, how far up, and how far away.</summary>
  private Vector3[] _seen = [];
  private float _left, _low;

  /// <summary>Which way one looks from somewhere around a model: 0 is in front of it, 90 on its left, and up is up.</summary>
  public static Vector3 From(float around, float above) {
    var (sin, cos) = MathF.SinCos(around * MathF.PI / 180);
    var (high, flat) = MathF.SinCos(above * MathF.PI / 180);
    return -new Vector3(sin * flat, high, cos * flat);
  }

  /// <summary>Where a point of the picture is, that far away.</summary>
  public Vector3 Place(int point, float far) => (Right * (_left + (((point % Wide) + .5f) * Size))) + (Up * (_low + (((point / Wide) + .5f) * Size))) + (Way * far);

  /// <param name="points">Three corners for every triangle.</param>
  /// <param name="way">Which way to look.</param>
  /// <param name="size">How large a point is.</param>
  /// <param name="most">The longest side that the picture can have, in points: they get larger if it has to.</param>
  /// <param name="drawn">How many of the triangles to draw. For the others there is room in the picture, so that one can compare it with another one.</param>
  public void Look(ReadOnlySpan<Vector3> points, Vector3 way, float size, int most = 2048, int drawn = int.MaxValue) {
    Way = Vector3.Normalize(way);
    Right = Vector3.Normalize(Vector3.Cross(Way, MathF.Abs(Way.Y) > .999f ? Vector3.UnitZ * MathF.Sign(Way.Y) : Vector3.UnitY));
    Up = Vector3.Cross(Right, Way);
    var turn = new Matrix4x4(Right.X, Up.X, Way.X, 0, Right.Y, Up.Y, Way.Y, 0, Right.Z, Up.Z, Way.Z, 0, 0, 0, 0, 1);

    if (_seen.Length < points.Length) _seen = new Vector3[points.Length];
    var (low, high) = points.Length == 0 ? (Vector3.Zero, Vector3.Zero) : (new Vector3(float.MaxValue), new Vector3(float.MinValue));
    for (var i = 0; i < points.Length; i++) {
      var p = _seen[i] = Vector3.TransformNormal(points[i], turn);
      (low, high) = (Vector3.Min(low, p), Vector3.Max(high, p));
    }

    Size = MathF.Max(size, MathF.Max(high.X - low.X, high.Y - low.Y) / (most - 4));
    (_left, _low) = (low.X - (Size * 1.5f), low.Y - (Size * 1.5f));
    (Wide, High) = ((int)((high.X - low.X) / Size) + 4, (int)((high.Y - low.Y) / Size) + 4);
    if (_picture.Length < Wide * High) _picture = new Sight[Wide * High];
    _picture.AsSpan(0, Wide * High).Fill(_nothing);
    for (var i = 0; i + 2 < points.Length && i / 3 < drawn; i += 3) Draw(_seen[i], _seen[i + 1], _seen[i + 2], i / 3);
  }

  private void Draw(Vector3 a, Vector3 b, Vector3 c, int face) {
    var scale = FINE / Size;
    int ax = (int)MathF.Round((a.X - _left) * scale), ay = (int)MathF.Round((a.Y - _low) * scale);
    int bx = (int)MathF.Round((b.X - _left) * scale), by = (int)MathF.Round((b.Y - _low) * scale);
    int cx = (int)MathF.Round((c.X - _left) * scale), cy = (int)MathF.Round((c.Y - _low) * scale);
    // Which points have their middle in the box around it.
    const int HALF = FINE / 2;
    int x0 = (Math.Min(ax, Math.Min(bx, cx)) + HALF - 1) / FINE, x1 = (Math.Max(ax, Math.Max(bx, cx)) - HALF) / FINE;
    int y0 = (Math.Min(ay, Math.Min(by, cy)) + HALF - 1) / FINE, y1 = (Math.Max(ay, Math.Max(by, cy)) - HALF) / FINE;
    if (x0 > x1 || y0 > y1) return;

    var area = ((long)(bx - ax) * (cy - ay)) - ((long)(cx - ax) * (by - ay));
    if (area == 0) return;
    var away = area < 0;
    double az = a.Z, bz = b.Z, cz = c.Z;
    if (away) (bx, by, bz, cx, cy, cz, area) = (cx, cy, cz, bx, by, bz, -area);

    // How far a point is inside each side. Points right on a side belong to the triangle on its left or above it, and never to both.
    static long Bias(int dx, int dy) => dy < 0 || (dy == 0 && dx < 0) ? 0 : -1;
    int px = (x0 * FINE) + HALF, py = (y0 * FINE) + HALF;
    var rowA = ((long)(cx - bx) * (py - by)) - ((long)(cy - by) * (px - bx)) + Bias(cx - bx, cy - by);
    var rowB = ((long)(ax - cx) * (py - cy)) - ((long)(ay - cy) * (px - cx)) + Bias(ax - cx, ay - cy);
    var rowC = ((long)(bx - ax) * (py - ay)) - ((long)(by - ay) * (px - ax)) + Bias(bx - ax, by - ay);
    long rightA = -(cy - by) * (long)FINE, rightB = -(ay - cy) * (long)FINE, rightC = -(by - ay) * (long)FINE;
    long upA = (cx - bx) * (long)FINE, upB = (ax - cx) * (long)FINE, upC = (bx - ax) * (long)FINE;
    double overB = (bz - az) / area, overC = (cz - az) / area, step = (rightB * overB) + (rightC * overC);
    for (var y = y0; y <= y1; y++, rowA += upA, rowB += upB, rowC += upC) {
      // Where the sides cross the row: a little generous, so they are asked once more at both ends.
      double from = 0, to = x1 - x0;
      if (!Cross(rowA, rightA, ref from, ref to) || !Cross(rowB, rightB, ref from, ref to) || !Cross(rowC, rightC, ref from, ref to) || from > to + 1) continue;
      int first = (int)from, last = (int)(to + .001);
      while (first <= last && ((rowA + (first * rightA)) | (rowB + (first * rightB)) | (rowC + (first * rightC))) < 0) first++;
      while (first <= last && ((rowA + (last * rightA)) | (rowB + (last * rightB)) | (rowC + (last * rightC))) < 0) last--;
      if (first > last) continue;

      var far = az + ((rowB + (first * rightB)) * overB) + ((rowC + (first * rightC)) * overC);
      foreach (ref var at in _picture.AsSpan((y * Wide) + x0 + first, last - first + 1)) {
        var here = (float)far;
        far += step;
        if (away) {
          if (here < at.Hidden) (at.Hidden, at.HiddenFace) = (here, face);
        }
        else if (here < at.First) {
          (at.Second, at.SecondFace, at.First, at.FirstFace) = (at.First, at.FirstFace, here, face);
        }
        else if (here < at.Second) {
          (at.Second, at.SecondFace) = (here, face);
        }
      }
    }
  }

  /// <summary>Leaves of a row only what is on the right side of a line. Not a word about the rest: maybe there is nothing.</summary>
  private static bool Cross(long row, long right, ref double from, ref double to) {
    if (right == 0) return row >= 0;
    var at = row / -(double)right;
    if (right > 0) from = Math.Max(from, at);
    else to = Math.Min(to, at);
    return true;
  }
}
