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
  public Mesh Refine(double maxEdge) {
    for (var pass = 0; pass < 8; pass++) {
      var output = new List<Poly>();
      var changed = false;
      foreach (var poly in Polys) {
        for (var i = 1; i + 1 < poly.V.Length; i++) {
          var tri = poly.V.Length == 3 ? poly : Fan(poly, i);
          changed |= Split(tri, maxEdge, output);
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

  private static bool Split(Poly tri, double maxEdge, List<Poly> output) {
    var v = tri.V;
    var s = tri.Sway;
    bool Long(int a, int b) => (v[a] - v[b]).Length > maxEdge + 1e-9;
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
