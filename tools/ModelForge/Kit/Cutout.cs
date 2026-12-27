using Outline = (double X, double Y)[];

namespace ModelForge.Kit;

/// <summary>
/// What comes off the scroll saw: flat shapes drawn in X and Y, with holes, whose edges are broken with a knife. They lie on their back at
/// z = 0 and look towards +Z. Outlines can also be cut out of each other.
/// </summary>
public static class Cutout {
  private const double SAME = 1e-9;

  /// <summary>A flat piece of wood. It has no back, because it's glued onto something.</summary>
  /// <param name="thick">How far its front is from its back.</param>
  /// <param name="bevel">How much of the edge has been taken off.</param>
  /// <param name="face">Paint of the front. Its edge is a little lighter.</param>
  /// <param name="side">Paint of the sides.</param>
  /// <param name="outer">Its outline.</param>
  /// <param name="holes">What has been sawn out of the middle.</param>
  public static Mesh Cut(double thick, double bevel, Paint face, Paint side, Outline outer, params Outline[] holes) {
    var m = new Mesh();
    Outline[] contours = [Turned(outer, left: true), .. holes.Select(hole => Turned(hole, left: false))];
    var inner = contours.Select(contour => Broken(contour, bevel, contours)).ToArray();
    void Band(Outline a, double za, Outline b, double zb, Paint paint) {
      for (var i = 0; i < a.Length; i++) {
        var j = (i + 1) % a.Length;
        m.Polys.Add(new Poly([(a[i].X, a[i].Y, za), (a[j].X, a[j].Y, za), (b[j].X, b[j].Y, zb), (b[i].X, b[i].Y, zb)], paint, smooth: true));
      }
    }
    for (var c = 0; c < contours.Length; c++) {
      Band(contours[c], 0, contours[c], thick - bevel, side);
      if (bevel > 0) Band(contours[c], thick - bevel, inner[c], thick, face.Light);
    }
    foreach (var (a, b, c) in Triangles(inner)) m.Polys.Add(new Poly([(a.X, a.Y, thick), (b.X, b.Y, thick), (c.X, c.Y, thick)], face));
    return m;
  }

  /// <summary>Only the front of a flat shape, at some height.</summary>
  public static Mesh Face(double z, Paint paint, Outline outer, params Outline[] holes) {
    var m = new Mesh();
    foreach (var (a, b, c) in Triangles([Turned(outer, left: true), .. holes.Select(hole => Turned(hole, left: false))])) m.Polys.Add(new Poly([(a.X, a.Y, z), (b.X, b.Y, z), (c.X, c.Y, z)], paint));
    return m;
  }

  // Outlines --------------------------------------------------------------------------------------------------------------

  public static double Area(Outline p) {
    var sum = 0.0;
    for (var i = 0; i < p.Length; i++) sum += (p[i].X * p[(i + 1) % p.Length].Y) - (p[(i + 1) % p.Length].X * p[i].Y);
    return sum / 2;
  }

  /// <summary>Makes sure that the wood is on the left, or on the right, of whoever walks along the outline.</summary>
  private static Outline Turned(Outline p, bool left) => Area(p) > 0 == left ? p : [.. p.Reverse()];

  /// <summary>Takes a strip as wide as this off the wood, which is on the left of the outline.</summary>
  public static Outline Shrink(Outline p, double w) {
    if (Math.Abs(w) < SAME) return p;
    var result = new (double, double)[p.Length];
    for (var i = 0; i < p.Length; i++) {
      var ((ax, ay), (bx, by), (cx, cy)) = (p[(i + p.Length - 1) % p.Length], p[i], p[(i + 1) % p.Length]);
      double l1 = Math.Sqrt(((bx - ax) * (bx - ax)) + ((by - ay) * (by - ay))), l2 = Math.Sqrt(((cx - bx) * (cx - bx)) + ((cy - by) * (cy - by)));
      double n1x = -(by - ay) / l1, n1y = (bx - ax) / l1, n2x = -(cy - by) / l2, n2y = (cx - bx) / l2;
      var k = w / Math.Max(.30, 1 + (n1x * n2x) + (n1y * n2y));
      result[i] = (bx + ((n1x + n2x) * k), by + ((n1y + n2y) * k));
    }
    return result;
  }

  /// <summary>The same for the edge of a cutout: towards a tip, where there isn't enough wood left, the strip gets thinner.</summary>
  internal static Outline Broken(Outline p, double w, Outline[] contours) {
    var full = Shrink(p, w);
    var result = new (double, double)[p.Length];
    for (var i = 0; i < p.Length; i++) {
      double dx = full[i].X - p[i].X, dy = full[i].Y - p[i].Y, room = 100;
      // How far it is to the other side, in steps as long as this one.
      foreach (var contour in contours) {
        for (var k = 0; k < contour.Length; k++) {
          var (a, b) = (contour[k], contour[(k + 1) % contour.Length]);
          if (Same(a, p[i]) || Same(b, p[i])) continue;
          double ex = b.X - a.X, ey = b.Y - a.Y, cross = (dx * ey) - (dy * ex);
          if (Math.Abs(cross) < SAME) continue;
          double t = (((a.X - p[i].X) * ey) - ((a.Y - p[i].Y) * ex)) / cross, u = (((a.X - p[i].X) * dy) - ((a.Y - p[i].Y) * dx)) / cross;
          if (t > 1e-6 && u is >= -1e-9 and <= 1 + 1e-9) room = Math.Min(room, t);
        }
      }
      var step = Math.Min(1, room * .38);
      result[i] = (p[i].X + (dx * step), p[i].Y + (dy * step));
    }
    return result;
  }

  public static bool Holds(Outline p, (double X, double Y) q) {
    var inside = false;
    for (int i = 0, j = p.Length - 1; i < p.Length; j = i++) {
      if (p[i].Y > q.Y != p[j].Y > q.Y && q.X < ((p[j].X - p[i].X) * (q.Y - p[i].Y) / (p[j].Y - p[i].Y)) + p[i].X) inside = !inside;
    }
    return inside;
  }

  private sealed class Corner((double X, double Y) at) {
    public readonly (double X, double Y) At = at;
    public Corner Next = null!, Before = null!;
    public Corner? Twin;
    public double Along;
    public bool Enters, Seen;
  }

  /// <summary>
  /// What two outlines have in common, however hollow they are: walks along one of them as long as it's inside the other, and changes over
  /// wherever they cross. They must not touch each other with a corner.
  /// </summary>
  public static List<Outline> Common(Outline a, Outline b) {
    static List<Corner> Ring(Outline p) {
      var ring = p.Select(at => new Corner(at)).ToList();
      for (var i = 0; i < ring.Count; i++) (ring[i].Next, ring[i].Before) = (ring[(i + 1) % ring.Count], ring[(i + ring.Count - 1) % ring.Count]);
      return ring;
    }
    static void Insert(Corner corner, Corner from) {
      var after = from;
      while (after.Next.Twin != null && after.Next.Along < corner.Along) after = after.Next;
      (corner.Before, corner.Next) = (after, after.Next);
      after.Next.Before = corner;
      after.Next = corner;
    }
    var (ringA, ringB) = (Ring(a), Ring(b));
    var crossings = new List<Corner>();
    for (var i = 0; i < a.Length; i++) {
      for (var j = 0; j < b.Length; j++) {
        var ((ax, ay), (cx, cy), (bx, by), (dx, dy)) = (a[i], a[(i + 1) % a.Length], b[j], b[(j + 1) % b.Length]);
        double rx = cx - ax, ry = cy - ay, sx = dx - bx, sy = dy - by, cross = (rx * sy) - (ry * sx);
        if (Math.Abs(cross) < SAME) continue;
        double t = (((bx - ax) * sy) - ((by - ay) * sx)) / cross, u = (((bx - ax) * ry) - ((by - ay) * rx)) / cross;
        if (t is <= 0 or >= 1 || u is <= 0 or >= 1) continue;
        (double, double) at = (ax + (t * rx), ay + (t * ry));
        Corner one = new(at) { Along = t }, two = new(at) { Along = u };
        (one.Twin, two.Twin) = (two, one);
        Insert(one, ringA[i]);
        Insert(two, ringB[j]);
        crossings.Add(one);
      }
    }
    if (crossings.Count == 0) return Holds(b, a[0]) ? [a] : Holds(a, b[0]) ? [b] : [];

    foreach (var (ring, other) in ((List<Corner>, Outline)[])[(ringA, b), (ringB, a)]) {
      var enters = !Holds(other, ring[0].At);
      for (var corner = ring[0].Next; corner != ring[0]; corner = corner.Next) {
        if (corner.Twin == null) continue;
        corner.Enters = enters;
        enters = !enters;
      }
    }
    var result = new List<Outline>();
    foreach (var start in crossings) {
      if (start.Seen) continue;
      var outline = new List<(double X, double Y)>();
      var corner = start;
      do {
        corner.Seen = corner.Twin!.Seen = true;
        var forward = corner.Enters;
        do {
          corner = forward ? corner.Next : corner.Before;
          outline.Add(corner.At);
        } while (corner.Twin == null);
        corner = corner.Twin;
      } while (!corner.Seen);
      result.Add([.. outline]);
    }
    return result;
  }

  // Triangles -------------------------------------------------------------------------------------------------------------

  private static double Turn((double X, double Y) a, (double X, double Y) b, (double X, double Y) c) => ((b.X - a.X) * (c.Y - a.Y)) - ((b.Y - a.Y) * (c.X - a.X));
  private static bool Same((double X, double Y) a, (double X, double Y) b) => Math.Abs(a.X - b.X) + Math.Abs(a.Y - b.Y) < SAME;

  private static bool Crosses((double X, double Y) a, (double X, double Y) b, (double X, double Y) c, (double X, double Y) d) =>
    !Same(a, c) && !Same(a, d) && !Same(b, c) && !Same(b, d) && Turn(a, b, c) > 0 != Turn(a, b, d) > 0 && Turn(c, d, a) > 0 != Turn(c, d, b) > 0;

  private static IEnumerable<((double X, double Y) A, (double X, double Y) B, (double X, double Y) C)> Triangles(Outline[] contours) {
    // Every hole is joined to the outline by the shortest way that doesn't cross anything: then there is only one outline left.
    var p = contours[0].ToList();
    foreach (var hole in contours.Skip(1).OrderByDescending(hole => hole.Max(q => q.X))) {
      var ways = from i in Enumerable.Range(0, p.Count) from j in Enumerable.Range(0, hole.Length) orderby Math.Pow(p[i].X - hole[j].X, 2) + Math.Pow(p[i].Y - hole[j].Y, 2) select (i, j);
      var (from, to) = ways.First(way => {
        var (a, b) = (p[way.i], hole[way.j]);
        return !Enumerable.Range(0, p.Count).Any(k => Crosses(a, b, p[k], p[(k + 1) % p.Count])) && !contours.Skip(1).Any(other => Enumerable.Range(0, other.Length).Any(k => Crosses(a, b, other[k], other[(k + 1) % other.Length])));
      });
      p.InsertRange(from + 1, [.. hole[to..], .. hole[..(to + 1)], p[from]]);
    }
    while (p.Count > 3) {
      var best = -1;
      var bestScore = double.MaxValue;
      for (var i = 0; i < p.Count; i++) {
        var (a, b, c) = (p[(i + p.Count - 1) % p.Count], p[i], p[(i + 1) % p.Count]);
        if (Turn(a, b, c) <= 1e-12) continue;
        if (p.Any(q => !Same(q, a) && !Same(q, b) && !Same(q, c) && Turn(a, b, q) > -1e-12 && Turn(b, c, q) > -1e-12 && Turn(c, a, q) > -1e-12)) continue;
        // Prefer compact ears: slivers shade badly.
        var score = Math.Pow(c.X - a.X, 2) + Math.Pow(c.Y - a.Y, 2);
        if (score >= bestScore) continue;
        (best, bestScore) = (i, score);
      }
      if (best < 0) {
        // Points on a straight line can be in the way of all the others, and nobody misses them.
        var straight = Enumerable.Range(0, p.Count).MinBy(i => Math.Abs(Turn(p[(i + p.Count - 1) % p.Count], p[i], p[(i + 1) % p.Count])));
        p.RemoveAt(straight);
        continue;
      }
      yield return (p[(best + p.Count - 1) % p.Count], p[best], p[(best + 1) % p.Count]);
      p.RemoveAt(best);
    }
    if (p.Count == 3 && Turn(p[0], p[1], p[2]) > 1e-12) yield return (p[0], p[1], p[2]);
  }
}
