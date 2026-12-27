using System.Numerics;

namespace ModelForge.Check;

/// <summary>
/// How a model holds together. Faces that share corners are one part, and parts that touch each other are glued. What is glued to nothing
/// hangs in the air.
/// </summary>
public static class Joints {
  /// <summary>As close as this is as good as glued.</summary>
  private const float GLUE = .004f;
  /// <summary>What begins this low stands on the ground.</summary>
  public const float GROUND = .004f;

  /// <summary>Some parts that hold on to each other, and the box around them.</summary>
  public readonly record struct Bunch(int Parts, Vector3 Low, Vector3 High) {
    public float Size => (High - Low).Length();
    public Vector3 Middle => (Low + High) / 2;
  }

  private sealed class Part {
    public readonly List<int> Faces = [];
    public Vector3 Low = new(float.MaxValue), High = new(float.MinValue);

    public bool Meets(Part other, float by) => Meet(Low, High, other.Low, other.High, by);
    public bool IsIn(Part other) => Vector3.Max(Low, other.Low) == Low && Vector3.Min(High, other.High) == High;
  }

  /// <summary>How many bunches of parts hang in the air, which one is the largest, and how far away from it everything else is.</summary>
  /// <param name="model">Of what has been put on it one only wants to know what it holds.</param>
  /// <param name="stands">Whether there is a ground at the height of zero.</param>
  public static (int Count, Bunch Largest, float Gap) Loose(Carving model, bool stands) {
    var parts = PartsOf(model);
    if (parts.Count < 2) return default;
    var faces = new Face[model.Count];
    for (var f = 0; f < faces.Length; f++) faces[f] = new Face(model.Points[f * 3], model.Points[(f * 3) + 1], model.Points[(f * 3) + 2]);
    var glued = new Sets(parts.Count);
    for (var i = 0; i < parts.Count; i++) {
      for (var j = i + 1; j < parts.Count; j++) {
        if (!glued.Same(i, j) && parts[i].Meets(parts[j], GLUE) && (Touch(faces, parts[i], parts[j]) || Hides(faces, parts[i], parts[j]) || Hides(faces, parts[j], parts[i]))) glued.Join(i, j);
      }
    }
    var bunches = parts.Select((part, i) => (Part: part, Bunch: glued.Of(i))).GroupBy(p => p.Bunch, p => p.Part)
      .Select(some => (Parts: some.ToList(), Box: new Bunch(some.Count(), some.Aggregate(new Vector3(float.MaxValue), (low, p) => Vector3.Min(low, p.Low)), some.Aggregate(new Vector3(float.MinValue), (high, p) => Vector3.Max(high, p.High)))))
      .OrderByDescending(some => some.Box.Size).ToList();
    // What doesn't stand on the ground hangs in the air. Where nothing does, it does if it isn't glued to the largest bunch.
    var grounded = stands && bunches.Any(some => some.Box.Low.Y <= GROUND);
    var loose = bunches.Where((some, i) => (grounded ? some.Box.Low.Y > GROUND : i > 0) && some.Parts.Any(part => part.Faces[0] < model.Own)).ToList();
    return loose.Count == 0 ? default : (loose.Count, loose[0].Box, Gap(faces, loose[0].Parts, [.. parts.Except(loose[0].Parts)]));
  }

  /// <summary>How much is missing until some parts would touch one of the others.</summary>
  private static float Gap(Face[] faces, List<Part> parts, List<Part> others) {
    var gap = float.MaxValue;
    foreach (var a in parts) {
      foreach (var b in others) {
        if (gap < float.MaxValue && !a.Meets(b, gap)) continue;
        foreach (var f in a.Faces) {
          foreach (var g in b.Faces) if (gap == float.MaxValue || Meet(faces[f].Low, faces[f].High, faces[g].Low, faces[g].High, gap)) gap = MathF.Min(gap, Apart(faces[f], faces[g]));
        }
      }
    }
    return gap;
  }

  private static List<Part> PartsOf(Carving model) {
    var (points, spots) = (model.Points, model.Spots);
    var joined = new Sets(points.Length);
    for (var i = 0; i < points.Length; i += 3) {
      joined.Join(spots[i], spots[i + 1]);
      joined.Join(spots[i], spots[i + 2]);
    }
    var parts = new Dictionary<int, Part>();
    for (var i = 0; i < points.Length; i += 3) {
      if (!parts.TryGetValue(joined.Of(spots[i]), out var part)) parts[joined.Of(spots[i])] = part = new Part();
      part.Faces.Add(i / 3);
      for (var k = i; k < i + 3; k++) (part.Low, part.High) = (Vector3.Min(part.Low, points[k]), Vector3.Max(part.High, points[k]));
    }
    return [.. parts.Values];
  }

  /// <summary>Things that are together with each other, and with whom.</summary>
  internal sealed class Sets(int count) {
    private readonly int[] _next = [.. Enumerable.Range(0, count)];

    public int Of(int i) {
      while (_next[i] != i) i = _next[i] = _next[_next[i]];
      return i;
    }

    public bool Same(int a, int b) => Of(a) == Of(b);
    public void Join(int a, int b) => _next[Of(a)] = Of(b);
  }

  // Geometry ---------------------------------------------------------------------------------------------------------------

  private static bool Meet(Vector3 low, Vector3 high, Vector3 otherLow, Vector3 otherHigh, float by) =>
    low.X <= otherHigh.X + by && otherLow.X <= high.X + by && low.Y <= otherHigh.Y + by && otherLow.Y <= high.Y + by && low.Z <= otherHigh.Z + by && otherLow.Z <= high.Z + by;

  /// <summary>A face with the box around it.</summary>
  private readonly struct Face(Vector3 a, Vector3 b, Vector3 c) {
    public readonly Vector3 A = a, B = b, C = c, Low = Vector3.Min(a, Vector3.Min(b, c)), High = Vector3.Max(a, Vector3.Max(b, c));

    /// <summary>The closest point of it.</summary>
    public Vector3 Closest(Vector3 p) {
      Vector3 ab = B - A, ac = C - A, ap = p - A, bp = p - B, cp = p - C;
      float a1 = Vector3.Dot(ab, ap), a2 = Vector3.Dot(ac, ap), b1 = Vector3.Dot(ab, bp), b2 = Vector3.Dot(ac, bp), c1 = Vector3.Dot(ab, cp), c2 = Vector3.Dot(ac, cp);
      if (a1 <= 0 && a2 <= 0) return A;
      if (b1 >= 0 && b2 <= b1) return B;
      if (c2 >= 0 && c1 <= c2) return C;
      float inA = (b1 * c2) - (c1 * b2), inB = (c1 * a2) - (a1 * c2), inC = (a1 * b2) - (b1 * a2);
      if (inC <= 0 && a1 >= 0 && b1 <= 0) return A + (ab * (a1 / (a1 - b1)));
      if (inB <= 0 && a2 >= 0 && c2 <= 0) return A + (ac * (a2 / (a2 - c2)));
      if (inA <= 0 && b2 - b1 >= 0 && c1 - c2 >= 0) return B + ((C - B) * ((b2 - b1) / (b2 - b1 + (c1 - c2))));
      return A + (((ab * inB) + (ac * inC)) / (inA + inB + inC));
    }

    /// <summary>Whether a line from one point to another goes through it.</summary>
    public bool Stops(Vector3 from, Vector3 to) {
      Vector3 way = to - from, ab = B - A, ac = C - A, side = Vector3.Cross(way, ac), off = from - A;
      var area = Vector3.Dot(ab, side);
      // In the plane of the face it goes along it, and not through it.
      if (area * area <= Vector3.Cross(ab, ac).LengthSquared() * way.LengthSquared() * 1e-10f) return false;
      var u = Vector3.Dot(off, side) / area;
      var turned = Vector3.Cross(off, ab);
      var v = Vector3.Dot(way, turned) / area;
      return u >= 0 && v >= 0 && u + v <= 1 && Vector3.Dot(ac, turned) / area is >= 0 and <= 1;
    }
  }

  private static bool Touch(Face[] faces, Part a, Part b) {
    // Only what is where both of them are.
    Vector3 low = Vector3.Max(a.Low, b.Low), high = Vector3.Min(a.High, b.High);
    bool IsThere(int f) => Meet(faces[f].Low, faces[f].High, low, high, GLUE);
    var others = b.Faces.FindAll(IsThere);
    return others.Count > 0 && a.Faces.Exists(f => IsThere(f) && others.Exists(g => Meet(faces[f].Low, faces[f].High, faces[g].Low, faces[g].High, GLUE) && Apart(faces[f], faces[g]) < GLUE));
  }

  /// <summary>How far away from each other two faces are: nothing if they cross.</summary>
  private static float Apart(in Face f, in Face g) {
    if (g.Stops(f.A, f.B) || g.Stops(f.B, f.C) || g.Stops(f.C, f.A) || f.Stops(g.A, g.B) || f.Stops(g.B, g.C) || f.Stops(g.C, g.A)) return 0;
    // It's either a corner and a face, or two edges that pass each other.
    var least = float.MaxValue;
    ReadOnlySpan<Vector3> mine = [f.A, f.B, f.C, f.A], theirs = [g.A, g.B, g.C, g.A];
    for (var i = 0; i < 3; i++) {
      least = MathF.Min(least, MathF.Min(Vector3.DistanceSquared(mine[i], g.Closest(mine[i])), Vector3.DistanceSquared(theirs[i], f.Closest(theirs[i]))));
      for (var j = 0; j < 3; j++) least = MathF.Min(least, Between(mine[i], mine[i + 1], theirs[j], theirs[j + 1]));
    }
    return MathF.Sqrt(least);
  }

  /// <summary>How close two edges come to each other, squared.</summary>
  private static float Between(Vector3 a, Vector3 b, Vector3 c, Vector3 d) {
    Vector3 ab = b - a, cd = d - c, ca = a - c;
    float aa = Vector3.Dot(ab, ab), cc = Vector3.Dot(cd, cd), both = Vector3.Dot(ab, cd), s = Vector3.Dot(ab, ca), t = Vector3.Dot(cd, ca), flat = (aa * cc) - (both * both);
    if (aa < 1e-12f || cc < 1e-12f) return float.MaxValue;
    var u = flat < 1e-12f ? 0 : Math.Clamp(((both * t) - (cc * s)) / flat, 0, 1);
    var v = Math.Clamp(((both * u) + t) / cc, 0, 1);
    u = Math.Clamp(((both * v) - s) / aa, 0, 1);
    return Vector3.DistanceSquared(a + (ab * u), c + (cd * v));
  }

  /// <summary>Whether a part is all inside another one, where nobody will ever see it: then there is an odd number of walls above it.</summary>
  private static bool Hides(Face[] faces, Part what, Part where) {
    if (!what.IsIn(where)) return false;
    var from = faces[what.Faces[0]].A;
    return where.Faces.Count(f => faces[f].Stops(from, from + new Vector3(.137f, 10, .071f))) % 2 == 1;
  }
}
