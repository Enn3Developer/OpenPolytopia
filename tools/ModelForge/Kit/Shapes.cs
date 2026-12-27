namespace ModelForge.Kit;

/// <summary>A half-space: everything beyond the plane is carved away, leaving a face painted P.</summary>
public readonly record struct Cut(V3 N, double D, Paint P) {
  public static Cut Through(V3 normal, V3 point, Paint paint) {
    var n = normal.Unit;
    return new Cut(n, n.Dot(point), paint);
  }
}

/// <summary>One step of a lathe profile: radius, height and the paint of the band above it.</summary>
public readonly record struct Ring(double R, double Y, Paint? P = null) {
  public static implicit operator Ring((double R, double Y) t) => new(t.R, t.Y);
  public static implicit operator Ring((double R, double Y, Paint P) t) => new(t.R, t.Y, t.P);
}

/// <summary>
/// The workshop. Two families of parts make the whole art style: knife-carved convex blocks with
/// painted edge highlights, and lathe-turned pegs.
/// </summary>
public static class Shapes {
  private const double EPS = 1e-7;

  // Carved blocks -----------------------------------------------------------

  /// <summary>Intersects half-spaces into a solid and chamfers its edges with the edge paint.</summary>
  public static Mesh Carve(IEnumerable<Cut> planes, double bevel = 0, bool corners = true, double sharp = 24, int seed = 0, double rough = 0) {
    var cuts = Distinct(planes);
    var faces = Polytope(cuts);
    if (bevel > 0) {
      var extra = Chamfers(cuts, faces, bevel, corners, sharp, new Dice(seed), rough);
      cuts.AddRange(extra);
      faces = Polytope(cuts);
    }
    var mesh = new Mesh();
    foreach (var (cut, v) in faces) mesh.Polys.Add(new Poly(v, cuts[cut].P));
    return mesh;
  }

  private static List<Cut> Distinct(IEnumerable<Cut> planes) {
    var result = new List<Cut>();
    foreach (var cut in planes) {
      if (!result.Any(c => (c.N - cut.N).Length < 1e-5 && Math.Abs(c.D - cut.D) < 1e-5)) result.Add(cut);
    }
    return result;
  }

  private static List<(int Cut, V3[] V)> Polytope(List<Cut> cuts) {
    var faces = new List<(int, V3[])>();
    for (var i = 0; i < cuts.Count; i++) {
      var n = cuts[i].N;
      var helper = Math.Abs(n.Y) < 0.9 ? V3.Up : new V3(1, 0, 0);
      var u = helper.Cross(n).Unit;
      var w = n.Cross(u);
      var c = n * cuts[i].D;
      const double FAR = 50;
      var poly = new List<V3> { c + ((u + w) * FAR), c + ((w - u) * FAR), c - ((u + w) * FAR), c + ((u - w) * FAR) };
      for (var j = 0; j < cuts.Count && poly.Count > 2; j++) {
        if (j != i) poly = Clip(poly, cuts[j].N, cuts[j].D);
      }
      poly = Weld(poly);
      if (poly.Count > 2) faces.Add((i, [.. poly]));
    }
    return faces;
  }

  private static List<V3> Clip(List<V3> poly, V3 n, double d) {
    var output = new List<V3>(poly.Count + 1);
    for (var i = 0; i < poly.Count; i++) {
      var a = poly[i];
      var b = poly[(i + 1) % poly.Count];
      var da = n.Dot(a) - d;
      var db = n.Dot(b) - d;
      if (da <= EPS) output.Add(a);
      if ((da < -EPS && db > EPS) || (da > EPS && db < -EPS)) output.Add(V3.Lerp(a, b, da / (da - db)));
    }
    return output;
  }

  private static List<V3> Weld(List<V3> poly) {
    var output = new List<V3>(poly.Count);
    foreach (var p in poly) {
      if (output.Count == 0 || (output[^1] - p).Length > 1e-5) output.Add(p);
    }
    while (output.Count > 1 && (output[0] - output[^1]).Length < 1e-5) output.RemoveAt(output.Count - 1);
    return output;
  }

  private static List<Cut> Chamfers(List<Cut> cuts, List<(int Cut, V3[] V)> faces, double bevel, bool corners, double sharp, Dice dice, double rough) {
    var result = new List<Cut>();
    (long, long, long) Key(V3 p) => ((long)Math.Round(p.X * 1e4), (long)Math.Round(p.Y * 1e4), (long)Math.Round(p.Z * 1e4));
    var edges = new Dictionary<((long, long, long), (long, long, long)), (int Face, V3 A)>();
    var points = new Dictionary<(long, long, long), (V3 P, List<(int Face, V3 In)> Uses)>();
    var minSin = Math.Sin(sharp / 2 * Math.PI / 180);

    foreach (var (cut, v) in faces) {
      for (var i = 0; i < v.Length; i++) {
        V3 a = v[i], b = v[(i + 1) % v.Length], z = v[(i + v.Length - 1) % v.Length];
        // Corner inset direction inside this face, scaled so it sits one bevel away from both edges.
        V3 e1 = (b - a).Unit, e2 = (z - a).Unit;
        var sine = Math.Max(0.35, e1.Cross(e2).Length);
        var ka = Key(a);
        if (!points.TryGetValue(ka, out var use)) points[ka] = use = (a, []);
        use.Uses.Add((cut, (e1 + e2) / sine));

        if (!edges.TryGetValue((Key(b), ka), out var other)) {
          edges[(ka, Key(b))] = (cut, a);
          continue;
        }
        V3 n1 = cuts[cut].N, n2 = cuts[other.Face].N;
        var halfSine = Math.Sqrt(Math.Max(0, (1 - n1.Dot(n2)) / 2));
        if (halfSine < minSin) continue;
        var n = (n1 + n2).Unit;
        var width = bevel * (1 + (rough * dice.Range(-0.7, 0.7)));
        var paint = n1.Y >= n2.Y ? cuts[cut].P : cuts[other.Face].P;
        result.Add(new Cut(n, n.Dot(a) - (width * halfSine), paint.Edge));
      }
    }

    if (!corners) return result;
    foreach (var (p, uses) in points.Values) {
      if (uses.Count < 3) continue;
      var n = uses.Aggregate(V3.Zero, (sum, use) => sum + cuts[use.Face].N).Unit;
      var depth = uses.Average(use => -n.Dot(use.In));
      if (depth < 0.3) continue;
      var paint = uses.Select(use => cuts[use.Face]).MaxBy(c => c.N.Y).P;
      result.Add(new Cut(n, n.Dot(p) - (bevel * Math.Min(depth, 1.6)), paint.Edge));
    }
    return result;
  }

  /// <summary>Box standing on the ground, centered in X and Z. The top can be narrower than the base.</summary>
  public static Mesh Box(double w, double h, double d, Paint paint, double bevel = 0.015, double? topW = null, double? topD = null, Paint? top = null) {
    double x = w / 2, z = d / 2, tx = (topW ?? w) / 2, tz = (topD ?? d) / 2;
    return Hull(paint, bevel, top, (x, 0, z), (-x, 0, z), (x, 0, -z), (-x, 0, -z), (tx, h, tz), (-tx, h, tz), (tx, h, -tz), (-tx, h, -tz));
  }

  /// <summary>Box centered on the origin in every direction.</summary>
  public static Mesh Block(double w, double h, double d, Paint paint, double bevel = 0.015) => Box(w, h, d, paint, bevel).Lift(-h / 2);

  /// <summary>Convex block from its corner points, whatever their order.</summary>
  public static Mesh Hull(Paint paint, double bevel, params V3[] points) => Hull(paint, bevel, null, points);

  public static Mesh Hull(Paint paint, double bevel, Paint? top, params V3[] points) =>
    Carve(HullCuts(points, n => n.Y > 0.75 && top is { } t ? t : paint), bevel);

  public static List<Cut> HullCuts(IReadOnlyList<V3> points, Func<V3, Paint> paint) {
    var cuts = new List<Cut>();
    for (var i = 0; i < points.Count; i++) {
      for (var j = i + 1; j < points.Count; j++) {
        for (var k = j + 1; k < points.Count; k++) {
          var n = (points[j] - points[i]).Cross(points[k] - points[i]);
          if (n.Length < 1e-9) continue;
          n = n.Unit;
          var d = n.Dot(points[i]);
          bool above = false, below = false;
          foreach (var p in points) {
            var side = n.Dot(p) - d;
            above |= side > 1e-6;
            below |= side < -1e-6;
          }
          if (above && below) continue;
          if (above) (n, d) = (-n, -d);
          if (!cuts.Any(c => (c.N - n).Length < 1e-4 && Math.Abs(c.D - d) < 1e-4)) cuts.Add(new Cut(n, d, paint(n)));
        }
      }
    }
    return cuts;
  }

  /// <summary>Gabled roof: ridge along X, eaves at y = 0.</summary>
  public static Mesh Gable(double w, double h, double d, Paint paint, double bevel = 0.015, double? ridge = null) {
    double x = w / 2, z = d / 2, r = (ridge ?? w) / 2;
    return Hull(paint, bevel, (x, 0, z), (-x, 0, z), (x, 0, -z), (-x, 0, -z), (r, h, 0), (-r, h, 0));
  }

  /// <summary>Four-sided pyramid roof.</summary>
  public static Mesh Pyramid(double w, double h, double d, Paint paint, double bevel = 0.015, double tip = 0.01) =>
    Box(w, h, d, paint, bevel, tip * 2, tip * 2);

  /// <summary>Chiselled stone, bush or crown: an ellipsoid roughed out with flat cuts.</summary>
  public static Mesh Rock(double rx, double ry, double rz, int facets, int seed, Paint paint, double bevel = 0, double rough = 0.1, double? floor = null) {
    var dice = new Dice(seed);
    var cuts = new List<Cut>();
    var golden = Math.PI * (3 - Math.Sqrt(5));
    var spin = dice.Range(0, Math.Tau);
    for (var i = 0; i < facets; i++) {
      var y = 1 - ((i + 0.5) * 2 / facets);
      var r = Math.Sqrt(1 - (y * y));
      var a = (golden * i) + spin;
      var n = (new V3(r * Math.Cos(a), y, r * Math.Sin(a)) + (dice.Direction() * 0.22)).Unit;
      var reach = Math.Sqrt((rx * rx * n.X * n.X) + (ry * ry * n.Y * n.Y) + (rz * rz * n.Z * n.Z));
      cuts.Add(new Cut(n, reach * (1 - dice.Range(0, rough)), paint));
    }
    if (floor is { } f) cuts.Add(new Cut((0, -1, 0), -f, paint.Shade));
    return Carve(cuts, bevel, corners: false, sharp: 30, seed: seed, rough: 0.5).Zenith();
  }

  // Turned pegs ---------------------------------------------------------------

  /// <summary>
  /// Turns a profile (bottom to top) on the lathe. Open ends are capped, sharp profile corners can be
  /// chamfered with the edge paint.
  /// </summary>
  public static Mesh Lathe(int sides, Paint paint, double bevel, params Ring[] profile) {
    var rings = Chamfer(profile, paint, bevel);
    if (rings[0].R > EPS) rings.Insert(0, new Ring(0, rings[0].Y, rings[0].P ?? paint));
    if (rings[^1].R > EPS) {
      rings[^1] = rings[^1] with { P = rings[^1].P ?? (rings.Count > 1 ? rings[^2].P?.Base ?? paint : paint) };
      rings.Add(new Ring(0, rings[^1].Y));
    }
    V3 At(Ring ring, int i) {
      var (sin, cos) = Math.SinCos((i + 0.5) * Math.Tau / sides);
      return new V3(ring.R * sin, ring.Y, ring.R * cos);
    }
    var mesh = new Mesh();
    for (var r = 0; r + 1 < rings.Count; r++) {
      Ring low = rings[r], high = rings[r + 1];
      if (low.R < EPS && high.R < EPS) continue;
      for (var i = 0; i < sides; i++) {
        V3[] v = low.R < EPS ? [At(low, 0), At(high, i + 1), At(high, i)]
          : high.R < EPS ? [At(low, i), At(low, i + 1), At(high, 0)]
          : [At(low, i), At(low, i + 1), At(high, i + 1), At(high, i)];
        mesh.Polys.Add(new Poly(v, low.P ?? paint, smooth: true));
      }
    }
    return mesh;
  }

  public static Mesh Lathe(int sides, Paint paint, params Ring[] profile) => Lathe(sides, paint, 0, profile);

  private static List<Ring> Chamfer(Ring[] profile, Paint paint, double bevel) {
    if (bevel <= 0) return [.. profile];
    var result = new List<Ring>();
    for (var i = 0; i < profile.Length; i++) {
      var p = profile[i];
      // Ends that will be capped turn a corner too, as if the profile continued to the axis.
      var before = i > 0 ? profile[i - 1] : new Ring(0, p.Y);
      var after = i + 1 < profile.Length ? profile[i + 1] : new Ring(0, p.Y);
      double ax = p.R - before.R, ay = p.Y - before.Y, bx = after.R - p.R, by = after.Y - p.Y;
      double la = Math.Sqrt((ax * ax) + (ay * ay)), lb = Math.Sqrt((bx * bx) + (by * by));
      var turn = la < EPS || lb < EPS ? 0 : ((ax * by) - (ay * bx)) / (la * lb);
      var aligned = la < EPS || lb < EPS ? 1 : ((ax * bx) + (ay * by)) / (la * lb);
      if (p.R < EPS || turn <= 0.35 || aligned > 0.9) {
        result.Add(p);
        continue;
      }
      double wa = Math.Min(bevel, la * 0.45), wb = Math.Min(bevel, lb * 0.45);
      var band = p.P ?? paint;
      result.Add(new Ring(p.R - (ax / la * wa), p.Y - (ay / la * wa), band.Edge));
      result.Add(new Ring(p.R + (bx / lb * wb), p.Y + (by / lb * wb), p.P));
    }
    return result;
  }

  /// <summary>Straight or tapered peg standing on the ground.</summary>
  public static Mesh Peg(double r, double h, Paint paint, double bevel = 0.012, int sides = 12, double? topR = null) =>
    Lathe(sides, paint, bevel, (r, 0), (topR ?? r, h));

  public static Mesh Cone(double r, double h, Paint paint, int sides = 10, double bevel = 0.0) =>
    Lathe(sides, paint, bevel, (r, 0), (0, h));

  /// <summary>Turned ball centered on the origin.</summary>
  public static Mesh Ball(double r, Paint paint, int sides = 12, int rings = 7, double squash = 1) {
    var profile = new Ring[rings + 1];
    for (var i = 0; i <= rings; i++) {
      var (sin, cos) = Math.SinCos(Math.PI * i / rings);
      profile[i] = new Ring(i == 0 || i == rings ? 0 : r * sin, -r * cos * squash);
    }
    return Lathe(sides, paint, 0, profile);
  }

  /// <summary>Upper half of a ball standing on the ground.</summary>
  public static Mesh Dome(double r, Paint paint, int sides = 12, int rings = 4, double squash = 1) {
    var profile = new Ring[rings + 1];
    for (var i = 0; i <= rings; i++) {
      var (sin, cos) = Math.SinCos(Math.PI / 2 * i / rings);
      profile[i] = new Ring(i == rings ? 0 : r * cos, r * sin * squash);
    }
    return Lathe(sides, paint, 0, profile);
  }

  /// <summary>Ring lying flat around the vertical axis.</summary>
  public static Mesh Torus(double r, double tube, Paint paint, int sides = 16, int around = 6) {
    var mesh = new Mesh();
    V3 At(int i, int j) {
      var (sa, ca) = Math.SinCos((i + 0.5) * Math.Tau / sides);
      var (sb, cb) = Math.SinCos((j + 0.5) * Math.Tau / around);
      return new V3((r + (tube * cb)) * sa, tube * sb, (r + (tube * cb)) * ca);
    }
    for (var i = 0; i < sides; i++) {
      for (var j = 0; j < around; j++) {
        mesh.Polys.Add(new Poly([At(i, j), At(i + 1, j), At(i + 1, j + 1), At(i, j + 1)], paint, smooth: true));
      }
    }
    return mesh.Outward();
  }

  // Cut from a plank ------------------------------------------------------------

  /// <summary>Extrudes an outline drawn in X and Z upwards. The outline may be concave.</summary>
  public static Mesh Slab((double X, double Z)[] outline, double h, Paint paint, double bevel = 0.012, bool bevelBottom = false, Paint? top = null) {
    var pts = outline.Select(p => (X: p.X, Y: -p.Z)).ToList();
    if (Area(pts) < 0) pts.Reverse();
    var inner = bevel > 0 ? Inset(pts, bevel) : pts;
    // At a tip that is thinner than its two chamfers together, they would come out on the other side. There they get as much wood as there is.
    if (bevel > 0 && Tangled(pts, inner)) inner = [.. Cutout.Broken([.. pts], bevel, [[.. pts]])];
    var mesh = new Mesh();
    V3 At((double X, double Y) p, double y) => new(p.X, y, -p.Y);
    void Band(List<(double X, double Y)> a, double ya, List<(double X, double Y)> b, double yb, Paint band) {
      for (var i = 0; i < a.Count; i++) {
        var j = (i + 1) % a.Count;
        mesh.Polys.Add(new Poly([At(a[i], ya), At(a[j], ya), At(b[j], yb), At(b[i], yb)], band));
      }
    }
    var lift = Math.Min(bevel, h * 0.45);
    var low = bevelBottom ? lift : 0;
    var topPaint = top ?? paint;
    if (bevelBottom) Band(inner, 0, pts, low, paint.Edge);
    Band(pts, low, pts, h - (bevel > 0 ? lift : 0), paint);
    if (bevel > 0) Band(pts, h - lift, inner, h, topPaint.Edge);
    foreach (var (a, b, c) in Triangulate(inner)) mesh.Polys.Add(new Poly([At(inner[a], h), At(inner[b], h), At(inner[c], h)], topPaint));
    var bottom = bevelBottom ? inner : pts;
    foreach (var (a, b, c) in Triangulate(bottom)) mesh.Polys.Add(new Poly([At(bottom[c], 0), At(bottom[b], 0), At(bottom[a], 0)], paint));
    return mesh;
  }

  /// <summary>How deep things stand in the water of flooded land. The game lowers them by as much.</summary>
  public const double WADE = .034;

  /// <summary>
  /// The line of foam around something that stands in the water: it follows every outline that it has at that height. Grass
  /// lets the water through, and gets none: around things that are thinner than the line and bend there would only be shreds.
  /// </summary>
  public static Mesh Foam(Mesh mesh, double width = .013) {
    // Where every face goes through the surface, and which way is out.
    List<(V3 From, V3 To)> cuts = [], bending = [];
    var ways = new Dictionary<(int, int), V3>();
    static (int, int) Key(V3 p) => ((int)Math.Round(p.X * 5e3), (int)Math.Round(p.Z * 5e3));
    foreach (var poly in mesh.Polys) {
      var ends = new List<V3>();
      for (var i = 0; i < poly.V.Length; i++) {
        var (a, b) = (poly.V[i], poly.V[(i + 1) % poly.V.Length]);
        if (a.Y < WADE != b.Y < WADE) ends.Add(V3.Lerp(a, b, (WADE - a.Y) / (b.Y - a.Y)));
      }
      if (ends.Count != 2 || (ends[0] - ends[1]).Length < 1e-3) continue;
      var way = (poly.Normal with { Y = 0 }).Unit;
      foreach (var end in ends) ways[Key(end)] = ways.GetValueOrDefault(Key(end)) + way;
      cuts.Add((ends[0], ends[1]));
      if (poly.Sway != null) bending.Add(cuts[^1]);
    }
    var foam = new Mesh();
    var grass = Thin(bending, width);
    V3 Out(V3 p) => ways[Key(p)] is { Length: > .2 } way ? p + (way.Unit * width) : p;
    foreach (var (a, b) in cuts.Where(cut => !grass.Contains(cut))) foam.Polys.Add(new Poly([a, b, Out(b), Out(a)], Paints.Snow));
    return foam.FaceUp().Lift(.0025);
  }

  /// <summary>Follows cuts that go on from each other, and picks those of outlines that aren't as wide as this anywhere.</summary>
  private static HashSet<(V3 From, V3 To)> Thin(List<(V3 From, V3 To)> cuts, double width) {
    const double HAIR = .002;
    var thin = new HashSet<(V3 From, V3 To)>();
    var left = cuts.ToList();
    while (left.Count > 0) {
      List<(V3 From, V3 To)> outline = [left[^1]];
      left.RemoveAt(left.Count - 1);
      for (var i = 0; i < outline.Count; i++) {
        var (from, to) = outline[i];
        bool GoesOn((V3 From, V3 To) cut) => Math.Min(Math.Min((cut.From - from).Length, (cut.From - to).Length), Math.Min((cut.To - from).Length, (cut.To - to).Length)) < HAIR;
        outline.AddRange(left.Where(GoesOn));
        left.RemoveAll(GoesOn);
      }
      var ends = outline.SelectMany(cut => (V3[])[cut.From, cut.To]).ToList();
      if (ends.Max(p => p.X) - ends.Min(p => p.X) < width && ends.Max(p => p.Z) - ends.Min(p => p.Z) < width) thin.UnionWith(outline);
    }
    return thin;
  }

  /// <summary>A shape sawn out of a plank: outline in X and Y, thickness centered on Z, both faces chamfered.</summary>
  public static Mesh Plate((double X, double Y)[] outline, double thickness, Paint paint, double bevel = 0.01) =>
    Slab([.. outline.Select(p => (p.X, -p.Y))], thickness, paint, Math.Min(bevel, thickness * 0.45), bevelBottom: true)
      .Tip(90).Move(0, 0, -thickness / 2);

  public static (double X, double Y)[] Circle(double r, int sides, double phase = 0.5, double sx = 1, double sy = 1) =>
    [.. Enumerable.Range(0, sides).Select(i => {
      var (sin, cos) = Math.SinCos((i + phase) * Math.Tau / sides);
      return (r * cos * sx, r * sin * sy);
    })];

  public static (double X, double Y)[] Star(int points, double outer, double inner, double phase = 0) =>
    [.. Enumerable.Range(0, points * 2).Select(i => {
      var (sin, cos) = Math.SinCos(((i / 2.0 / points) + phase) * Math.Tau);
      var r = i % 2 == 0 ? outer : inner;
      return (r * sin, r * cos);
    })];

  private static double Area(List<(double X, double Y)> p) {
    var sum = 0.0;
    for (var i = 0; i < p.Count; i++) {
      var (ax, ay) = p[i];
      var (bx, by) = p[(i + 1) % p.Count];
      sum += (ax * by) - (bx * ay);
    }
    return sum / 2;
  }

  /// <summary>Whether an outline has got into its own way when something was taken off: an edge goes backwards, or two of them cross.</summary>
  private static bool Tangled(List<(double X, double Y)> before, List<(double X, double Y)> after) {
    var n = before.Count;
    static double Side((double X, double Y) a, (double X, double Y) b, (double X, double Y) p) => ((b.X - a.X) * (p.Y - a.Y)) - ((b.Y - a.Y) * (p.X - a.X));
    for (var i = 0; i < n; i++) {
      var j = (i + 1) % n;
      if (((before[j].X - before[i].X) * (after[j].X - after[i].X)) + ((before[j].Y - before[i].Y) * (after[j].Y - after[i].Y)) < -1e-12) return true;
      for (var k = i + 2; k < n; k++) {
        var l = (k + 1) % n;
        if (l == i) continue;
        if (Side(after[i], after[j], after[k]) * Side(after[i], after[j], after[l]) < -1e-15 && Side(after[k], after[l], after[i]) * Side(after[k], after[l], after[j]) < -1e-15) return true;
      }
    }
    return false;
  }

  private static List<(double X, double Y)> Inset(List<(double X, double Y)> p, double w) {
    var result = new List<(double, double)>();
    for (var i = 0; i < p.Count; i++) {
      var (ax, ay) = p[(i + p.Count - 1) % p.Count];
      var (bx, by) = p[i];
      var (cx, cy) = p[(i + 1) % p.Count];
      double l1 = Math.Sqrt(((bx - ax) * (bx - ax)) + ((by - ay) * (by - ay)));
      double l2 = Math.Sqrt(((cx - bx) * (cx - bx)) + ((cy - by) * (cy - by)));
      // Inward normals of the two edges of a counter-clockwise outline.
      double n1x = -(by - ay) / l1, n1y = (bx - ax) / l1, n2x = -(cy - by) / l2, n2y = (cx - bx) / l2;
      var k = w / Math.Max(0.35, 1 + (n1x * n2x) + (n1y * n2y));
      result.Add((bx + ((n1x + n2x) * k), by + ((n1y + n2y) * k)));
    }
    return result;
  }

  private static List<(int, int, int)> Triangulate(List<(double X, double Y)> p) {
    var index = Enumerable.Range(0, p.Count).ToList();
    var result = new List<(int, int, int)>();
    double Turn(int a, int b, int c) => ((p[b].X - p[a].X) * (p[c].Y - p[a].Y)) - ((p[b].Y - p[a].Y) * (p[c].X - p[a].X));
    while (index.Count > 3) {
      var best = -1;
      var bestScore = double.MinValue;
      for (var i = 0; i < index.Count; i++) {
        int a = index[(i + index.Count - 1) % index.Count], b = index[i], c = index[(i + 1) % index.Count];
        var turn = Turn(a, b, c);
        if (turn <= 1e-12) continue;
        if (index.Any(q => q != a && q != b && q != c && Turn(a, b, q) >= 0 && Turn(b, c, q) >= 0 && Turn(c, a, q) >= 0)) continue;
        // Prefer compact ears: slivers shade badly.
        double dx = p[c].X - p[a].X, dy = p[c].Y - p[a].Y;
        var score = -((dx * dx) + (dy * dy));
        if (score <= bestScore) continue;
        (best, bestScore) = (i, score);
      }
      if (best < 0) best = 0;
      result.Add((index[(best + index.Count - 1) % index.Count], index[best], index[(best + 1) % index.Count]));
      index.RemoveAt(best);
    }
    result.Add((index[0], index[1], index[2]));
    return result;
  }

  // Swept and lofted ---------------------------------------------------------------

  /// <summary>Sweeps a round section along a path. A zero radius closes to a point.</summary>
  public static Mesh Tube(V3[] path, double[] radii, Paint paint, int sides = 7, bool smooth = true) {
    var rings = new List<V3[]>();
    var tangent = (path[1] - path[0]).Unit;
    var side = (Math.Abs(tangent.Y) < 0.9 ? V3.Up : new V3(1, 0, 0)).Cross(tangent).Unit;
    for (var i = 0; i < path.Length; i++) {
      var t = i == 0 ? path[1] - path[0] : i == path.Length - 1 ? path[i] - path[i - 1] : (path[i + 1] - path[i]).Unit + (path[i] - path[i - 1]).Unit;
      t = t.Unit;
      side = (side - (t * side.Dot(t))).Unit;
      var up = t.Cross(side);
      var r = Math.Max(radii[Math.Min(i, radii.Length - 1)], 1e-4);
      rings.Add([.. Enumerable.Range(0, sides).Select(k => {
        var (sin, cos) = Math.SinCos((k + 0.5) * Math.Tau / sides);
        return path[i] + (side * (r * cos)) + (up * (r * sin));
      })]);
    }
    return Loft(rings, paint, smooth);
  }

  public static Mesh Tube(V3 from, V3 to, double r, Paint paint, int sides = 7, double? endR = null) =>
    Tube([from, to], [r, endR ?? r], paint, sides);

  /// <summary>Smooth path through control points, for horns, tails, ropes and bows.</summary>
  public static V3[] Curve(int steps, params V3[] points) {
    var result = new List<V3>();
    for (var s = 0; s + 1 < points.Length; s++) {
      V3 p0 = points[Math.Max(0, s - 1)], p1 = points[s], p2 = points[s + 1], p3 = points[Math.Min(points.Length - 1, s + 2)];
      for (var i = 0; i < steps; i++) {
        var t = (double)i / steps;
        result.Add((((p1 * 2) + ((p2 - p0) * t) + (((p0 * 2) - (p1 * 5) + (p2 * 4) - p3) * (t * t)) + (((p1 * 3) - p0 - (p2 * 3) + p3) * (t * t * t))) / 2));
      }
    }
    result.Add(points[^1]);
    return [.. result];
  }

  /// <summary>Skins a stack of outlines with the same number of points and caps both ends.</summary>
  public static Mesh Loft(IReadOnlyList<V3[]> rings, Paint paint, bool smooth = false) {
    var mesh = new Mesh();
    var n = rings[0].Length;
    for (var r = 0; r + 1 < rings.Count; r++) {
      for (var i = 0; i < n; i++) {
        var j = (i + 1) % n;
        mesh.Polys.Add(new Poly([rings[r][i], rings[r][j], rings[r + 1][j], rings[r + 1][i]], paint, smooth));
      }
    }
    foreach (var (ring, last) in ((V3[], bool)[])[(rings[0], false), (rings[^1], true)]) {
      var center = ring.Aggregate(V3.Zero, (sum, p) => sum + p) / n;
      if (ring.Max(p => (p - center).Length) < 1e-3) continue;
      if (Hollow(ring, center) is { } corners) {
        foreach (var (a, b, c) in Triangulate(corners)) mesh.Polys.Add(new Poly(last ? [ring[a], ring[b], ring[c]] : [ring[c], ring[b], ring[a]], paint, smooth));
        continue;
      }
      for (var i = 0; i < n; i++) {
        var j = (i + 1) % n;
        mesh.Polys.Add(new Poly(last ? [ring[i], ring[j], center] : [ring[j], ring[i], center], paint, smooth));
      }
    }
    return mesh.Outward();
  }

  /// <summary>
  /// An outline whose middle isn't inside of it, like that of a sail full of wind, laid flat; or nothing, when all of it can be seen from the middle.
  /// </summary>
  private static List<(double X, double Y)>? Hollow(V3[] ring, V3 center) {
    var normal = new Poly(ring, default).Normal;
    var inside = Enumerable.Range(0, ring.Length).All(i => normal.Dot((ring[i] - center).Cross(ring[(i + 1) % ring.Length] - center)) > -1e-9);
    if (inside) return null;
    var side = (Math.Abs(normal.Y) < .9 ? V3.Up : new V3(1, 0, 0)).Cross(normal).Unit;
    var up = normal.Cross(side);
    return [.. ring.Select(p => (side.Dot(p), up.Dot(p)))];
  }
}
