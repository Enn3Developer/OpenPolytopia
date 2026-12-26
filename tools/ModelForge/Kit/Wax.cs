namespace ModelForge.Kit;

/// <summary>
/// For what is soft. Shapes are given by how far a point is from them, less than nothing inside; so they can melt into each other, and one
/// skin goes around all of them.
/// </summary>
public static class Wax {
  /// <summary>An egg. The distance is only right close to it, and that's where it counts.</summary>
  public static double Egg(V3 p, V3 at, V3 r) {
    V3 d = p - at, one = new(d.X / r.X, d.Y / r.Y, d.Z / r.Z), two = new(one.X / r.X, one.Y / r.Y, one.Z / r.Z);
    return one.Length < 1e-9 ? -Math.Min(r.X, Math.Min(r.Y, r.Z)) : one.Length * (one.Length - 1) / two.Length;
  }

  /// <summary>A sausage that gets thinner towards one end.</summary>
  public static double Sausage(V3 p, V3 a, V3 b, double ra, double rb) {
    V3 along = b - a, from = p - a;
    var t = Math.Clamp(from.Dot(along) / Math.Max(1e-12, along.Dot(along)), 0, 1);
    return (from - (along * t)).Length - (ra + ((rb - ra) * t));
  }

  /// <summary>Where a point is along a path, from 0 to 1 and as far as the last piece would go on, and how it gets there from the path.</summary>
  public static (double At, V3 Off) Along(IReadOnlyList<V3> path, V3 p) {
    var (at, off) = (0.0, new V3(1e9, 0, 0));
    for (var i = 0; i + 1 < path.Count; i++) {
      var way = path[i + 1] - path[i];
      var t = Math.Clamp((p - path[i]).Dot(way) / way.Dot(way), 0, i + 2 == path.Count ? 2 : 1);
      var from = p - (path[i] + (way * t));
      if (from.Length < off.Length) (at, off) = ((i + t) / (path.Count - 1), from);
    }
    return (at, off);
  }

  /// <summary>Puts two shapes together. The larger the last number, the softer the seam.</summary>
  public static double Melt(double a, double b, double soft) {
    var h = Math.Max(soft - Math.Abs(a - b), 0) / soft;
    return Math.Min(a, b) - (h * h * soft / 4);
  }

  /// <summary>Which way is out.</summary>
  public static V3 Out(Func<V3, double> shape, V3 p) {
    const double E = 1e-4;
    return new V3(shape(p + new V3(E, 0, 0)) - shape(p - new V3(E, 0, 0)), shape(p + new V3(0, E, 0)) - shape(p - new V3(0, E, 0)), shape(p + new V3(0, 0, E)) - shape(p - new V3(0, 0, E))).Unit;
  }

  /// <summary>The point of the skin that one reaches from somewhere outside.</summary>
  public static V3 Touch(Func<V3, double> shape, V3 from, V3 way) {
    var at = from;
    for (var i = 0; i < 80; i++) {
      var d = shape(at);
      if (Math.Abs(d) < 1e-5) break;
      at += way * (d * .8);
    }
    return at;
  }

  /// <summary>
  /// The skin around a shape: one corner in every cell that it goes through, moved onto the skin, and a face across every edge that has one end
  /// inside and the other one outside.
  /// </summary>
  /// <param name="shape">How far a point is from it.</param>
  /// <param name="low">Corner of the room that is searched.</param>
  /// <param name="high">The opposite corner.</param>
  /// <param name="step">How large a cell is, and with it the faces.</param>
  /// <param name="paint">Paint of all of it.</param>
  public static Mesh Skin(Func<V3, double> shape, V3 low, V3 high, double step, Paint paint) {
    int nx = (int)Math.Ceiling((high.X - low.X) / step), ny = (int)Math.Ceiling((high.Y - low.Y) / step), nz = (int)Math.Ceiling((high.Z - low.Z) / step);
    V3 At(int x, int y, int z) => low + new V3(x * step, y * step, z * step);
    var far = new double[nx + 1, ny + 1, nz + 1];
    for (var x = 0; x <= nx; x++) for (var y = 0; y <= ny; y++) for (var z = 0; z <= nz; z++) far[x, y, z] = shape(At(x, y, z));

    var corners = new V3?[nx, ny, nz];
    V3 Corner(int x, int y, int z) {
      if (corners[x, y, z] is { } known) return known;
      var (sum, count) = (V3.Zero, 0);
      foreach (var (ax, ay, az, bx, by, bz) in _edges) {
        double a = far[x + ax, y + ay, z + az], b = far[x + bx, y + by, z + bz];
        if (a < 0 == b < 0) continue;
        sum += V3.Lerp(At(x + ax, y + ay, z + az), At(x + bx, y + by, z + bz), a / (a - b));
        count++;
      }
      var at = sum / count;
      for (var i = 0; i < 4; i++) at -= Out(shape, at) * shape(at);
      corners[x, y, z] = at;
      return at;
    }

    var m = new Mesh();
    void Face(V3 a, V3 b, V3 c, V3 d, bool turned) {
      V3[] v = turned ? [d, c, b, a] : [a, b, c, d];
      // Four corners are hardly ever in one plane: the shorter way across is the better one.
      if ((v[0] - v[2]).Length <= (v[1] - v[3]).Length) m.Polys.AddRange([new Poly([v[0], v[1], v[2]], paint, smooth: true), new Poly([v[0], v[2], v[3]], paint, smooth: true)]);
      else m.Polys.AddRange([new Poly([v[0], v[1], v[3]], paint, smooth: true), new Poly([v[1], v[2], v[3]], paint, smooth: true)]);
    }
    for (var x = 1; x < nx; x++) {
      for (var y = 1; y < ny; y++) {
        for (var z = 1; z < nz; z++) {
          var inside = far[x, y, z] < 0;
          if (inside != far[x + 1, y, z] < 0) Face(Corner(x, y - 1, z - 1), Corner(x, y, z - 1), Corner(x, y, z), Corner(x, y - 1, z), !inside);
          if (inside != far[x, y + 1, z] < 0) Face(Corner(x - 1, y, z - 1), Corner(x - 1, y, z), Corner(x, y, z), Corner(x, y, z - 1), !inside);
          if (inside != far[x, y, z + 1] < 0) Face(Corner(x - 1, y - 1, z), Corner(x, y - 1, z), Corner(x, y, z), Corner(x - 1, y, z), !inside);
        }
      }
    }
    m.Polys.RemoveAll(p => (p.V[1] - p.V[0]).Cross(p.V[2] - p.V[0]).Length < 1e-9);
    return m;
  }

  private static readonly (int, int, int, int, int, int)[] _edges = [
    (0, 0, 0, 1, 0, 0), (0, 1, 0, 1, 1, 0), (0, 0, 1, 1, 0, 1), (0, 1, 1, 1, 1, 1), (0, 0, 0, 0, 1, 0), (1, 0, 0, 1, 1, 0), (0, 0, 1, 0, 1, 1), (1, 0, 1, 1, 1, 1), (0, 0, 0, 0, 0, 1), (1, 0, 0, 1, 0, 1), (0, 1, 0, 0, 1, 1), (1, 1, 0, 1, 1, 1),
  ];
}
