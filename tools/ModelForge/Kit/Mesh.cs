namespace ModelForge.Kit;

/// <summary>A convex polygon, counter-clockwise from the outside, painted with one swatch.</summary>
public sealed class Poly(V3[] v, Paint paint, bool smooth = false) {
  public V3[] V = v;
  public Paint P = paint;
  public bool Smooth = smooth;
  /// <summary>How much wind moves each corner, 0 when null.</summary>
  public double[]? Sway;

  public V3 Normal {
    get {
      var n = V3.Zero;
      for (var i = 0; i < V.Length; i++) {
        var a = V[i];
        var b = V[(i + 1) % V.Length];
        n += new V3((a.Y - b.Y) * (a.Z + b.Z), (a.Z - b.Z) * (a.X + b.X), (a.X - b.X) * (a.Y + b.Y));
      }
      return n.Unit;
    }
  }

  public V3 Center => V.Aggregate(V3.Zero, (sum, p) => sum + p) / V.Length;
  public Poly Copy() => new((V3[])V.Clone(), P, Smooth) { Sway = (double[]?)Sway?.Clone() };

  public void Flip() {
    Array.Reverse(V);
    if (Sway != null) Array.Reverse(Sway);
  }
}

/// <summary>A bag of polygons with chainable modelling operations. Operations edit in place.</summary>
public sealed class Mesh {
  public readonly List<Poly> Polys = [];

  public static Mesh Of(params Mesh[] parts) => new Mesh().Add(parts);

  public Mesh Add(params Mesh[] parts) {
    foreach (var part in parts) Polys.AddRange(part.Polys);
    return this;
  }

  public Mesh Copy() {
    var copy = new Mesh();
    foreach (var poly in Polys) copy.Polys.Add(poly.Copy());
    return copy;
  }

  // Placement ---------------------------------------------------------------

  public Mesh Map(Func<V3, V3> map) {
    foreach (var poly in Polys) {
      for (var i = 0; i < poly.V.Length; i++) poly.V[i] = map(poly.V[i]);
    }
    return this;
  }

  public Mesh Move(double x, double y, double z) => Map(p => p + new V3(x, y, z));
  public Mesh Move(V3 by) => Map(p => p + by);
  public Mesh Lift(double y) => Move(0, y, 0);
  public Mesh Scale(double k) => Map(p => p * k);

  public Mesh Scale(double x, double y, double z) {
    Map(p => new V3(p.X * x, p.Y * y, p.Z * z));
    return x * y * z < 0 ? Flip() : this;
  }

  /// <summary>Turns around the vertical axis: positive degrees go from +Z (front) towards +X.</summary>
  public Mesh Turn(double degrees) => Map(p => p.Rotate((0, 1, 0), degrees));
  /// <summary>Tips forwards (towards +Z) for positive degrees.</summary>
  public Mesh Tip(double degrees) => Map(p => p.Rotate((1, 0, 0), degrees));
  /// <summary>Rolls sideways, towards -X for positive degrees.</summary>
  public Mesh Roll(double degrees) => Map(p => p.Rotate((0, 0, 1), degrees));
  public Mesh Mirror() => Scale(-1, 1, 1);
  /// <summary>Adds a copy mirrored across the X = 0 plane.</summary>
  public Mesh Both() => Add(Copy().Mirror());

  /// <summary>Points the +Y axis of the part along a direction.</summary>
  public Mesh Aim(V3 direction) {
    var d = direction.Unit;
    var axis = V3.Up.Cross(d);
    if (axis.Length < 1e-9) return d.Y > 0 ? this : Tip(180);
    var degrees = Math.Acos(Math.Clamp(d.Y, -1, 1)) * 180 / Math.PI;
    return Map(p => p.Rotate(axis, degrees));
  }

  public Mesh Flip() {
    foreach (var poly in Polys) poly.Flip();
    return this;
  }

  // Shape -------------------------------------------------------------------

  /// <summary>Bends the part along Y around the X axis: tops lean towards +Z.</summary>
  public Mesh Bend(double degreesPerUnit) => Map(p => {
    if (Math.Abs(degreesPerUnit) < 1e-9 || p.Y <= 0) return p;
    var k = degreesPerUnit * Math.PI / 180;
    var radius = 1 / k;
    var (sin, cos) = Math.SinCos(p.Y * k);
    return new V3(p.X, (radius - p.Z) * sin, radius - ((radius - p.Z) * cos));
  });

  /// <summary>Small deterministic wobble per vertex, the trace of a knife instead of a machine.</summary>
  public Mesh Whittle(double amount, int seed) {
    double Hash(V3 p, int salt) {
      var h = HashCode(Math.Round(p.X, 4), Math.Round(p.Y, 4), Math.Round(p.Z, 4), seed + salt);
      return ((h & 0xFFFFFF) / (double)0xFFFFFF * 2) - 1;
    }
    return Map(p => p + new V3(Hash(p, 1) * amount, Hash(p, 2) * amount, Hash(p, 3) * amount));
  }

  private static uint HashCode(double x, double y, double z, int salt) {
    unchecked {
      var h = (uint)salt * 2654435761u;
      foreach (var v in (double[])[x, y, z]) {
        h ^= (uint)(int)Math.Round(v * 10000);
        h *= 0x85EBCA6B;
        h ^= h >> 13;
        h *= 0xC2B2AE35;
        h ^= h >> 16;
      }
      return h;
    }
  }

  /// <summary>Splits long edges so baked shading has vertices to live on. Never opens cracks.</summary>
  public Mesh Refine(double maxEdge) => Refine((a, b) => (a - b).Length > maxEdge + 1e-9);

  /// <summary>Splits every edge that is asked for. The answer must not depend on which end comes first.</summary>
  private Mesh Refine(Func<V3, V3, bool> split, int passes = 8) {
    for (var pass = 0; pass < passes; pass++) {
      var output = new List<Poly>();
      var changed = false;
      foreach (var poly in Polys) {
        for (var i = 1; i + 1 < poly.V.Length; i++) {
          var tri = poly.V.Length == 3 ? poly : Fan(poly, i);
          changed |= Split(tri, split, output);
        }
      }
      if (!changed) return this;
      Polys.Clear();
      Polys.AddRange(output);
    }
    return this;
  }

  private static Poly Fan(Poly poly, int i) => new([poly.V[0], poly.V[i], poly.V[i + 1]], poly.P, poly.Smooth) {
    Sway = poly.Sway == null ? null : [poly.Sway[0], poly.Sway[i], poly.Sway[i + 1]],
  };

  private static bool Split(Poly tri, Func<V3, V3, bool> split, List<Poly> output) {
    var v = tri.V;
    var s = tri.Sway;
    bool Long(int a, int b) => split(v[a], v[b]);
    V3 Mid(int a, int b) => (v[a] + v[b]) / 2;
    double MidSway(int a, int b) => s == null ? 0 : (s[a] + s[b]) / 2;
    void Emit(V3 a, V3 b, V3 c, double sa, double sb, double sc) =>
      output.Add(new Poly([a, b, c], tri.P, tri.Smooth) { Sway = s == null ? null : [sa, sb, sc] });

    bool l0 = Long(0, 1), l1 = Long(1, 2), l2 = Long(2, 0);
    var count = (l0 ? 1 : 0) + (l1 ? 1 : 0) + (l2 ? 1 : 0);
    if (count == 0) {
      output.Add(tri);
      return false;
    }
    if (count == 3) {
      V3 a = Mid(0, 1), b = Mid(1, 2), c = Mid(2, 0);
      double sa = MidSway(0, 1), sb = MidSway(1, 2), sc = MidSway(2, 0);
      Emit(v[0], a, c, s?[0] ?? 0, sa, sc);
      Emit(a, v[1], b, sa, s?[1] ?? 0, sb);
      Emit(c, b, v[2], sc, sb, s?[2] ?? 0);
      Emit(a, b, c, sa, sb, sc);
      return true;
    }
    // Rotate so the pattern starts at corner 0.
    var shift = count == 1 ? (l0 ? 0 : l1 ? 1 : 2) : (!l0 ? 1 : !l1 ? 2 : 0);
    int i0 = shift, i1 = (shift + 1) % 3, i2 = (shift + 2) % 3;
    double w0 = s?[i0] ?? 0, w1 = s?[i1] ?? 0, w2 = s?[i2] ?? 0;
    var m01 = Mid(i0, i1);
    var s01 = MidSway(i0, i1);
    if (count == 1) {
      Emit(v[i0], m01, v[i2], w0, s01, w2);
      Emit(m01, v[i1], v[i2], s01, w1, w2);
      return true;
    }
    // Edges (i0,i1) and (i1,i2) are long, (i2,i0) is not.
    var m12 = Mid(i1, i2);
    var s12 = MidSway(i1, i2);
    Emit(m01, v[i1], m12, s01, w1, s12);
    Emit(v[i0], m01, m12, w0, s01, s12);
    Emit(v[i0], m12, v[i2], w0, s12, w2);
    return true;
  }

  /// <summary>Turns the faces outwards, for closed shapes built without caring about winding.</summary>
  public Mesh Outward() {
    var volume = 0.0;
    foreach (var poly in Polys) {
      for (var i = 1; i + 1 < poly.V.Length; i++) volume += poly.V[0].Dot(poly.V[i].Cross(poly.V[i + 1]));
    }
    return volume < 0 ? Flip() : this;
  }

  /// <summary>
  /// Gives a skin a back, so that one can look at it from the other side, too: the same faces once more, wherever <paramref name="inside"/> moves them, and
  /// a hem all along where the skin ends. Without a lining there is only the hem, for what is full up to there.
  /// </summary>
  /// <param name="inside">Where the inner side is, for every point of the outer one.</param>
  /// <param name="hem">Paint of the edge between both.</param>
  /// <param name="lining">Paint of the inner side.</param>
  public Mesh Lined(Func<V3, V3> inside, Func<Paint, Paint> hem, Func<Paint, Paint>? lining = null) {
    static (long, long, long) Key(V3 p) => ((long)Math.Round(p.X * 2e4), (long)Math.Round(p.Y * 2e4), (long)Math.Round(p.Z * 2e4));
    var edges = Polys.SelectMany(poly => poly.V.Select((p, i) => (Key(p), Key(poly.V[(i + 1) % poly.V.Length])))).ToHashSet();
    var back = new List<Poly>();
    foreach (var poly in Polys) {
      for (var i = 0; i < poly.V.Length; i++) {
        var j = (i + 1) % poly.V.Length;
        // Where there is a neighbor, its edge goes the other way.
        if (edges.Contains((Key(poly.V[j]), Key(poly.V[i])))) continue;
        back.Add(new Poly([poly.V[j], poly.V[i], inside(poly.V[i]), inside(poly.V[j])], hem(poly.P)) { Sway = poly.Sway is { } s ? [s[j], s[i], s[i], s[j]] : null });
      }
      if (lining == null) continue;
      // The other way round, but from the same corner: a face that isn't quite flat has to be folded along the same line on both sides.
      var n = poly.V.Length;
      back.Add(new Poly([.. Enumerable.Range(0, n).Select(i => inside(poly.V[(n - i) % n]))], lining(poly.P), poly.Smooth) { Sway = poly.Sway is { } sway ? [.. Enumerable.Range(0, n).Select(i => sway[(n - i) % n])] : null });
    }
    Polys.AddRange(back);
    return this;
  }

  /// <summary>The place on the skin that is the closest to a point, for whatever has to sit on something round.</summary>
  public V3 Closest(V3 p) {
    var (best, found) = (double.MaxValue, p);
    void Try(V3 q) { var far = (q - p).Length; if (far < best) (best, found) = (far, q); }
    foreach (var poly in Polys) {
      for (var i = 0; i < poly.V.Length; i++) {
        V3 a = poly.V[i], way = poly.V[(i + 1) % poly.V.Length] - a;
        if (way.Length > 1e-9) Try(a + (way * Math.Clamp((p - a).Dot(way) / way.Dot(way), 0, 1)));
        if (i < 1 || i + 1 >= poly.V.Length) continue;
        // Right above a corner of the face, or not above it at all.
        V3 o = poly.V[0], u = a - o, v = poly.V[i + 1] - o, n = u.Cross(v), d = p - o;
        var area = n.Dot(n);
        if (area < 1e-18) continue;
        double s = d.Cross(v).Dot(n) / area, t = u.Cross(d).Dot(n) / area;
        if (s >= 0 && t >= 0 && s + t <= 1) Try(o + (u * s) + (v * t));
      }
    }
    return found;
  }

  /// <summary>Turns every face towards the sky; for flat decals.</summary>
  public Mesh FaceUp() {
    foreach (var poly in Polys.Where(p => p.Normal.Y < 0)) Array.Reverse(poly.V);
    return this;
  }

  // Paint -------------------------------------------------------------------

  public Mesh Repaint(Func<V3, V3, Paint, Paint> pick) {
    foreach (var poly in Polys) poly.P = pick(poly.Center, poly.Normal, poly.P);
    return this;
  }

  public Mesh Repaint(Paint paint) => Repaint((_, _, p) => paint with { Step = p.Step });

  /// <summary>
  /// Paints through a stencil: whatever lies where it gives more than nothing. Faces are cut along the line, so that it's as smooth as the stencil
  /// and has no steps.
  /// </summary>
  public Mesh Stencil(Func<V3, double> open, Func<Paint, Paint> pick) {
    // What is narrower than a face would be lost, or drawn as a hair: such faces are divided first.
    Refine((a, b) => (a - b).Length > .014 && Enumerable.Range(0, 9).Select(i => open(V3.Lerp(a, b, i / 8.0)) > 0).ToArray() is var seen && Enumerable.Range(0, 8).Count(i => seen[i] != seen[i + 1]) > 1, 2);
    var result = new List<Poly>();
    foreach (var poly in Polys) {
      var at = poly.V.Select(open).ToArray();
      if (at.All(a => a <= 0)) result.Add(poly);
      else if (at.All(a => a >= 0)) {
        poly.P = pick(poly.P);
        result.Add(poly);
      }
      else {
        foreach (var side in (int[])[1, -1]) {
          var (v, sway) = (new List<V3>(), new List<double>());
          for (var i = 0; i < at.Length; i++) {
            var j = (i + 1) % at.Length;
            if (at[i] * side >= 0) {
              v.Add(poly.V[i]);
              sway.Add(poly.Sway?[i] ?? 0);
            }
            if (at[i] * at[j] >= 0) continue;
            var t = Crossing(open, poly.V[i], poly.V[j], at[i], at[j]);
            v.Add(V3.Lerp(poly.V[i], poly.V[j], t));
            sway.Add(poly.Sway == null ? 0 : poly.Sway[i] + ((poly.Sway[j] - poly.Sway[i]) * t));
          }
          if (v.Count > 2) result.Add(new Poly([.. v], side > 0 ? pick(poly.P) : poly.P, poly.Smooth) { Sway = poly.Sway == null ? null : [.. sway] });
        }
      }
    }
    Polys.Clear();
    Polys.AddRange(result);
    return this;
  }

  /// <summary>Where a line crosses the edge between two corners, by halving. Both faces at an edge have to get the same answer, whichever way they go around.</summary>
  private static double Crossing(Func<V3, double> open, V3 a, V3 b, double atA, double atB) {
    var swapped = a.X != b.X ? a.X > b.X : a.Y != b.Y ? a.Y > b.Y : a.Z > b.Z;
    if (swapped) (a, b, atA, atB) = (b, a, atB, atA);
    double low = 0, high = 1;
    for (var i = 0; i < 12; i++) {
      var half = (low + high) / 2;
      if (open(V3.Lerp(a, b, half)) > 0 == atA > 0) low = half;
      else high = half;
    }
    var t = (low + high) / 2;
    return swapped ? 1 - t : t;
  }

  /// <summary>Zenithal highlight: facets facing the light take the light step, undersides the shade.</summary>
  public Mesh Zenith(double light = 0.62, double shade = -0.25) => Repaint((_, n, p) =>
    p.Step == 3 ? p : n.Y > light ? p.Light : n.Y < shade ? p.Shade : p.Base);

  /// <summary>Tones edge highlights down to the light step, for foliage and other soft things.</summary>
  public Mesh Soften() => Repaint((_, _, p) => p.Step == 3 ? p.Light : p);

  /// <summary>Paints a strip down the front (+Z) of a turned part, like a tabard or a stole.</summary>
  public Mesh Front(Paint paint, double degrees, double from = double.MinValue, double to = double.MaxValue) => Repaint((c, n, p) =>
    c.Y >= from && c.Y <= to && n.Y < .9 && Math.Abs(Math.Atan2(c.X, c.Z)) * 180 / Math.PI < degrees ? paint with { Step = p.Step } : p);

  public Mesh Smooth(bool smooth = true) {
    foreach (var poly in Polys) poly.Smooth = smooth;
    return this;
  }

  /// <summary>Marks how much the wind moves the part, usually growing with height.</summary>
  public Mesh Wind(Func<V3, double> weight) {
    foreach (var poly in Polys) poly.Sway = [.. poly.V.Select(p => Math.Clamp(weight(p), 0, 1))];
    return this;
  }

  public (V3 Min, V3 Max) Bounds() {
    var min = new V3(double.MaxValue, double.MaxValue, double.MaxValue);
    var max = -min;
    foreach (var p in Polys.SelectMany(poly => poly.V)) {
      min = new V3(Math.Min(min.X, p.X), Math.Min(min.Y, p.Y), Math.Min(min.Z, p.Z));
      max = new V3(Math.Max(max.X, p.X), Math.Max(max.Y, p.Y), Math.Max(max.Z, p.Z));
    }
    return (min, max);
  }
}
