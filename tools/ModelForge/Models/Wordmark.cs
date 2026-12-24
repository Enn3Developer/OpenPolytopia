using ModelForge.Kit;
using static ModelForge.Kit.Paints;
using static ModelForge.Kit.Shapes;

namespace ModelForge.Models;

/// <summary>The name of the game as painted wooden letters on a dark board cut around them.</summary>
public static class Wordmark {
  private const string NAME = "OpenPolytopia";
  private const double SCALE = 1 / 1000.0;
  private const double THICK = 0.17;
  private const double BOARD = 0.12;
  private const double RIM = 0.062;
  private const double CHAMFER = 0.022;

  private static readonly Paint[] _paints = [Crimson, Gold, Leaf, Sea, Pumpkin, Crimson, Gold, Leaf, Sea, Pumpkin, Crimson, Gold, Leaf];
  /// <summary>Nobody sets thirteen letters perfectly straight by hand.</summary>
  private static readonly double[] _tilts = [-3, 2, -1.5, 2.5, -2.5, 1.5, -2, 2, -1, 2.5, -2, 1.5, 3];

  public static IEnumerable<Model> All() => [
    new Model("table/wordmark", Build()) { Grounded = false },
    new Model("table/emblem", Emblem()) { Grounded = false },
  ];

  /// <summary>The first letter of the name as a frame: with a head coming out of it, it is the icon of the game.</summary>
  private static Mesh Emblem() => Mesh.Of(
    Plate(Circle(1.08, 12), .2, Walnut, .04),
    Plate(Circle(.80, 12), .06, Sea, .01).Move(0, 0, .11),
    Ring(Circle(.98, 12), Circle(.72, 12), Crimson, .24, .05).Move(0, 0, .2));

  /// <summary>A character of the lettering sawn out of a thin plank: a unit high, standing in the middle of the origin.</summary>
  public static Mesh Sign(char character, double thick, Paint paint) {
    var glyph = Letters.All()[character];
    var sign = new Mesh();
    foreach (var (outline, hole) in Strokes(glyph)) sign.Add(hole == null ? Plate(outline, thick, paint, thick * .3) : Ring(outline, hole, paint, thick, thick * .3));
    return sign.Move(-glyph.Advance * SCALE / 2, -.35, 0).Scale(1 / .7, 1 / .7, 1);
  }

  private static Mesh Build() {
    var glyphs = Letters.All();
    var mesh = new Mesh();
    var x = 0.0;
    for (var i = 0; i < NAME.Length; i++) {
      var glyph = glyphs[NAME[i]];
      var width = glyph.Advance * SCALE;
      var letter = new Mesh();
      foreach (var (outline, hole) in Strokes(glyph)) {
        letter.Add((hole == null ? Plate(outline, THICK, _paints[i], CHAMFER) : Ring(outline, hole, _paints[i])).Move(0, 0, BOARD));
        letter.Add(Plate(Swell(outline, RIM), BOARD, Walnut, .014).Move(0, 0, -.01));
        if (char.ToUpperInvariant(NAME[i]) == 'P') letter.Add(Plate(Middle(outline), BOARD, Walnut).Move(0, 0, -.02));
      }
      mesh.Add(letter.Move(-width / 2, -.35, 0).Roll(_tilts[i]).Move(x + (width / 2), .35 + (i % 2 == 0 ? .012 : -.012), 0));
      x += width;
    }
    return mesh.Move(-x / 2, 0, 0);
  }

  /// <summary>Strokes of a letter, each with the hole in it if there is one.</summary>
  private static IEnumerable<((double X, double Y)[] Outline, (double X, double Y)[]? Hole)> Strokes(Glyph glyph) {
    var contours = glyph.Contours.Select(c => c.Select(p => (X: p.X * SCALE, Y: p.Y * SCALE)).ToArray()).ToList();
    for (var i = 0; i < contours.Count; i++) {
      var outline = contours[i];
      var hollow = i + 1 < contours.Count && Math.Sign(Area(contours[i + 1])) != Math.Sign(Area(outline));
      yield return (outline, hollow ? contours[++i] : null);
    }
  }

  /// <summary>Like a plate, with a hole: every side of the outline goes to the nearest corners of the hole.</summary>
  private static Mesh Ring((double X, double Y)[] outline, (double X, double Y)[] hole, Paint paint, double thick = THICK, double chamfer = CHAMFER) {
    if (Area(outline) < 0) outline = [.. outline.Reverse()];
    (double X, double Y)[] inner = [.. outline.Select(p => hole.MinBy(q => Square(q.X - p.X) + Square(q.Y - p.Y)))];
    var (topOut, topIn) = (Swell(outline, -chamfer), inner.Select((p, k) => Toward(p, outline[k], chamfer)).ToArray());
    double top = thick / 2, edge = top - chamfer, bottom = -top;
    var mesh = new Mesh();
    for (var k = 0; k < outline.Length; k++) {
      var next = (k + 1) % outline.Length;
      Add([At(topOut[k], top), At(topOut[next], top), At(topIn[next], top), At(topIn[k], top)]);
      Add([At(outline[k], edge), At(outline[next], edge), At(topOut[next], top), At(topOut[k], top)]);
      Add([At(outline[k], bottom), At(outline[next], bottom), At(outline[next], edge), At(outline[k], edge)]);
      Add([At(inner[next], edge), At(inner[k], edge), At(topIn[k], top), At(topIn[next], top)]);
      Add([At(inner[next], bottom), At(inner[k], bottom), At(inner[k], edge), At(inner[next], edge)]);
    }
    return mesh;

    static V3 At((double X, double Y) p, double z) => new(p.X, p.Y, z);

    // Two sides that share a corner of the hole leave nothing between them there.
    void Add(V3[] corners) {
      V3[] distinct = [.. corners.Where((c, k) => (c - corners[(k + 1) % corners.Length]).Length > 1e-6)];
      if (distinct.Length >= 3) mesh.Polys.Add(new Poly(distinct, paint));
    }
  }

  /// <summary>What is left in the middle of a stroke that turns back on itself.</summary>
  private static (double X, double Y)[] Middle((double X, double Y)[] stroke) {
    var (left, right) = (stroke.Min(p => p.X) + (RIM / 2), stroke.Max(p => p.X) - (RIM * 2));
    var (low, high) = (stroke.Min(p => p.Y) + RIM, stroke.Max(p => p.Y) - RIM);
    return right - left < RIM ? [(left, low), (left + RIM, low), (left + RIM, high), (left, high)] : [(left, low), (right, low), (right, high), (left, high)];
  }

  private static (double X, double Y) Toward((double X, double Y) from, (double X, double Y) to, double by) {
    var (x, y) = Unit(to.X - from.X, to.Y - from.Y);
    return (from.X + (x * by), from.Y + (y * by));
  }

  private static double Square(double v) => v * v;

  private static double Area((double X, double Y)[] p) {
    var sum = 0.0;
    for (var i = 0; i < p.Length; i++) sum += (p[i].X * p[(i + 1) % p.Length].Y) - (p[(i + 1) % p.Length].X * p[i].Y);
    return sum / 2;
  }

  /// <summary>Same outline, larger by <paramref name="by"/> on every side.</summary>
  private static (double X, double Y)[] Swell((double X, double Y)[] outline, double by) {
    var side = Math.Sign(Area(outline));
    var swollen = new (double, double)[outline.Length];
    for (var i = 0; i < outline.Length; i++) {
      var (p, a, b) = (outline[i], outline[(i + outline.Length - 1) % outline.Length], outline[(i + 1) % outline.Length]);
      var (ax, ay) = Unit(p.X - a.X, p.Y - a.Y);
      var (bx, by2) = Unit(b.X - p.X, b.Y - p.Y);
      var (nx, ny) = Unit(ay + by2, -ax - bx);
      var reach = by / Math.Max(.45, (nx * ay) - (ny * ax));
      swollen[i] = (p.X + (nx * reach * side), p.Y + (ny * reach * side));
    }
    return swollen;
  }

  private static (double, double) Unit(double x, double y) {
    var length = Math.Max(1e-9, Math.Sqrt((x * x) + (y * y)));
    return (x / length, y / length);
  }
}
