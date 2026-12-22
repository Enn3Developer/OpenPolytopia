namespace ModelForge.Kit;

/// <summary>Bakes ambient occlusion into vertices: crevices and undersides get darker paint washes.</summary>
public sealed class Occlusion {
  private const int LEAF = 4;

  private readonly V3[] _a, _b, _c;
  private readonly int[] _order;
  private readonly List<(V3 Min, V3 Max, int Left, int Right, int Start, int Count)> _nodes = [];
  private readonly bool _ground;
  private readonly double _reach;
  private readonly V3[] _rays;

  public Occlusion(Mesh mesh, bool ground, double reach, int rays) {
    var tris = new List<(V3, V3, V3)>();
    foreach (var poly in mesh.Polys) {
      for (var i = 1; i + 1 < poly.V.Length; i++) tris.Add((poly.V[0], poly.V[i], poly.V[i + 1]));
    }
    _a = [.. tris.Select(t => t.Item1)];
    _b = [.. tris.Select(t => t.Item2)];
    _c = [.. tris.Select(t => t.Item3)];
    _order = [.. Enumerable.Range(0, tris.Count)];
    _ground = ground;
    _reach = reach;
    _rays = new V3[rays];
    var golden = Math.PI * (3 - Math.Sqrt(5));
    for (var i = 0; i < rays; i++) {
      var r = Math.Sqrt((i + 0.5) / rays);
      _rays[i] = new V3(r * Math.Cos(i * golden), Math.Sqrt(1 - (r * r)), r * Math.Sin(i * golden));
    }
    if (tris.Count > 0) Build(0, tris.Count);
  }

  /// <summary>1 = open to the sky, 0 = fully hidden.</summary>
  public double At(V3 point, V3 normal) {
    var origin = point + (normal * 0.004);
    var side = (Math.Abs(normal.Y) < 0.9 ? V3.Up : new V3(1, 0, 0)).Cross(normal).Unit;
    var front = normal.Cross(side);
    var hidden = 0.0;
    foreach (var ray in _rays) {
      var dir = (side * ray.X) + (normal * ray.Y) + (front * ray.Z);
      var t = Nearest(origin, dir);
      if (_ground && dir.Y < -1e-6) t = Math.Min(t, Math.Max(0, origin.Y / -dir.Y) * 1.6);
      if (t < _reach) hidden += 1 - (t / _reach);
    }
    return 1 - (hidden / _rays.Length);
  }

  private int Build(int start, int count) {
    V3 min = new(1e9, 1e9, 1e9), max = new(-1e9, -1e9, -1e9);
    for (var i = start; i < start + count; i++) {
      foreach (var p in (V3[])[_a[_order[i]], _b[_order[i]], _c[_order[i]]]) {
        min = new V3(Math.Min(min.X, p.X), Math.Min(min.Y, p.Y), Math.Min(min.Z, p.Z));
        max = new V3(Math.Max(max.X, p.X), Math.Max(max.Y, p.Y), Math.Max(max.Z, p.Z));
      }
    }
    var index = _nodes.Count;
    _nodes.Add((min, max, -1, -1, start, count));
    if (count <= LEAF) return index;
    var size = max - min;
    double Axis(V3 v) => size.X >= size.Y && size.X >= size.Z ? v.X : size.Y >= size.Z ? v.Y : v.Z;
    var slice = _order[start..(start + count)];
    Array.Sort(slice.Select(t => Axis(_a[t] + _b[t] + _c[t])).ToArray(), slice);
    slice.CopyTo(_order, start);
    var half = count / 2;
    var left = Build(start, half);
    var right = Build(start + half, count - half);
    _nodes[index] = (min, max, left, right, start, count);
    return index;
  }

  private double Nearest(V3 o, V3 d) {
    var best = _reach;
    if (_nodes.Count == 0) return best;
    var inverse = new V3(1 / d.X, 1 / d.Y, 1 / d.Z);
    Span<int> stack = stackalloc int[64];
    var top = 0;
    stack[top++] = 0;
    while (top > 0) {
      var node = _nodes[stack[--top]];
      double x1 = (node.Min.X - o.X) * inverse.X, x2 = (node.Max.X - o.X) * inverse.X;
      double y1 = (node.Min.Y - o.Y) * inverse.Y, y2 = (node.Max.Y - o.Y) * inverse.Y;
      double z1 = (node.Min.Z - o.Z) * inverse.Z, z2 = (node.Max.Z - o.Z) * inverse.Z;
      var near = Math.Max(Math.Max(Math.Min(x1, x2), Math.Min(y1, y2)), Math.Min(z1, z2));
      var far = Math.Min(Math.Min(Math.Max(x1, x2), Math.Max(y1, y2)), Math.Max(z1, z2));
      if (far < Math.Max(near, 0) || near > best) continue;
      if (node.Left >= 0) {
        stack[top++] = node.Left;
        stack[top++] = node.Right;
        continue;
      }
      for (var i = node.Start; i < node.Start + node.Count; i++) {
        var t = _order[i];
        V3 e1 = _b[t] - _a[t], e2 = _c[t] - _a[t];
        var p = d.Cross(e2);
        var det = e1.Dot(p);
        if (Math.Abs(det) < 1e-12) continue;
        var s = o - _a[t];
        var u = s.Dot(p) / det;
        if (u is < 0 or > 1) continue;
        var q = s.Cross(e1);
        var v = d.Dot(q) / det;
        if (v < 0 || u + v > 1) continue;
        var hit = e2.Dot(q) / det;
        if (hit > 1e-6 && hit < best) best = hit;
      }
    }
    return best;
  }
}
