using ModelForge.Kit;
using static ModelForge.Kit.Paints;
using static ModelForge.Kit.Shapes;
using static ModelForge.Models.Heads;

namespace ModelForge.Models.Special;

/// <summary>What more than one legend needs: faces that aren't human, feathers and flowers, cold fire, wheels with teeth, and shapes that aren't round.</summary>
internal static class Handiwork {
  /// <summary>Right hand first, because that's where the weapon is.</summary>
  internal static readonly int[] _sides = [-1, 1];

  // Faces ----------------------------------------------------------------------------------------------------------------------------------

  /// <summary>For a stencil: more than nothing inside an oval that is turned by some degrees.</summary>
  internal static double Oval(double x, double y, double a, double b, double degrees = 0) {
    var (sin, cos) = Math.SinCos(degrees * Math.PI / 180);
    double u = (x * cos) + (y * sin), v = (y * cos) - (x * sin);
    return 1 - Math.Pow(u / a, 2) - Math.Pow(v / b, 2);
  }

  /// <summary>The same eyes that everybody on the board has, as far apart and as high on the skull as a face needs them.</summary>
  internal static Mesh Eyes(double spread, double up, double size = 1, double r = R) {
    var m = new Mesh();
    foreach (var s in _sides) m.Add(Pin(Ball(.0195 * size, Ink, 9, 6).Scale(1, 1.55, .45), s * spread, up, r), Pin(Ball(.006 * size, Snow.Edge, 5, 4), (s * spread) + 3, up + 7.5, r + (.0085 * size)));
    return m;
  }

  internal static Mesh Cheeks(double spread, double up, double r = R) {
    var m = new Mesh();
    foreach (var s in _sides) m.Add(Pin(Ball(.021, Rose, 8, 5).Scale(1, .8, .22), s * spread, up, r));
    return m;
  }

  /// <summary>An arm in a sleeve, with a hand of any color. Both ends are inside of something.</summary>
  internal static Mesh Limb(V3 shoulder, V3 hand, Paint sleeve, Paint skin, double r = .036, V3? elbow = null) {
    var bend = elbow ?? (V3.Lerp(shoulder, hand, .5) + new V3(Math.Sign(shoulder.X) * .022, .004, -.012));
    return Mesh.Of(Tube([shoulder, bend, V3.Lerp(bend, hand, .84)], [r * 1.12, r, r * .94], sleeve, 8), Ball(r, skin, 9, 6).Move(hand));
  }

  // Things that grow, burn or turn ---------------------------------------------------------------------------------------------------------

  /// <summary>Outline of a feather, a leaf or a petal that stands on the ground, for a <see cref="Shapes.Plate"/>.</summary>
  internal static (double, double)[] Petal(double w, double h, double widest = .55) => [(-w * .30, 0), (w * .30, 0), (w * .50, h * widest), (w * .34, h * .84), (0, h), (-w * .34, h * .84), (-w * .50, h * widest)];

  /// <summary>Five petals around a heart, looking towards +Z.</summary>
  internal static Mesh Flower(double r, Paint petals, Paint heart) {
    var m = new Mesh();
    for (var i = 0; i < 5; i++) m.Add(Hull(petals, r * .12, (0, 0, 0), (-r * .36, r * .55, r * .22), (r * .36, r * .55, r * .22), (-r * .22, r, r * .16), (r * .22, r, r * .16), (0, r * .6, 0)).Roll(i * 72));
    return m.Add(Ball(r * .26, heart, 7, 5).Move(0, 0, r * .16));
  }

  /// <summary>Cold fire in the color of the player, cut like everything else: a few tongues around a higher one.</summary>
  internal static Mesh Flame(double r, double h, int seed, int tongues = 5) {
    // The light edges are only worth it where somebody can see them.
    var edge = r < .05 ? 0 : .002;
    var (m, dice) = (Hull(Neon.Light, edge, (-r * .5, 0, -r * .5), (r * .5, 0, -r * .5), (-r * .5, 0, r * .5), (r * .5, 0, r * .5), (r * .1, h * .72, 0), (0, h * .3, r * .5), (0, h * .3, -r * .5), (r * .5, h * .28, 0), (-r * .5, h * .28, 0)), new Dice(seed));
    for (var i = 0; i < tongues; i++) {
      // No two paints end at the same height: most fires hang in the air, and one can look at them from below.
      double a = (i * 360.0 / tongues) + dice.Jitter(16), k = dice.Range(.62, 1), low = r * .03 * (1 + (i % 2));
      m.Add(Hull(i % 2 == 0 ? Neon : Neon.Shade, edge, (-r * .36, low, r * .30), (r * .36, low, r * .30), (0, low, r), (-r * .30, h * k * .42, r * .74), (r * .24, h * k * .46, r * .70), (0, h * k * .36, r * 1.12), (r * .16, h * k, r * .62)).Turn(a));
    }
    return m.Wind(p => Math.Clamp(p.Y / h, 0, 1) * .8);
  }

  /// <summary>A wheel with teeth, looking towards +Z.</summary>
  internal static Mesh Gear(double r, double thick, int teeth, Paint paint) {
    var outline = new List<(double, double)>();
    for (var i = 0; i < teeth; i++) {
      foreach (var (t, k) in ((double, double)[])[(.0, .82), (.22, .82), (.32, 1), (.66, 1), (.76, .82)]) {
        var (sin, cos) = Math.SinCos((i + t) * Math.Tau / teeth);
        outline.Add((sin * r * k, cos * r * k));
      }
    }
    return Mesh.Of(Plate([.. outline], thick, paint, r * .05), Lathe(8, Walnut, 0, (r * .26, -.001), (r * .24, (thick / 2) + .004)).Tip(90));
  }

  /// <summary>A hoop that one can look through, lying flat: <paramref name="wide"/> from the inside to the outside, and <paramref name="tall"/>.</summary>
  internal static Mesh Hoop(double r, double wide, double tall, Paint paint, Paint? tire = null, int sides = 16) => Lathe(sides, paint, Math.Min(wide, tall) * .22,
    (r - wide, -tall / 2, paint), (r - (tall * .18), -tall / 2, tire ?? paint), (r, 0, tire ?? paint), (r - (tall * .18), tall / 2, paint), (r - wide, tall / 2, paint), (r - wide, -tall / 2)).Open().Smooth(false);

  /// <summary>The long lance of the riders in armor; origin in the grip, pointing up.</summary>
  internal static Mesh Lance(Paint? tip = null) => Mesh.Of(
    // There is a whole hand in the guard.
    Lathe(8, Cream, .004, (.014, -.24, Cream), (.016, -.05, Tint), (.041, -.012, Tint), (.038, .016), (.021, .05, Cream), (.018, .20, Tint), (.016, .34, Cream), (.012, .50, tip ?? Steel), (0, .62)), Parts.Banner(.13, .085).Turn(180).Move(-.012, .36, 0));

  // Shapes ---------------------------------------------------------------------------------------------------------------------------------

  /// <summary>Two directions across a path at each of its points, which turn with it but never around it.</summary>
  private static (V3 Side, V3 Up)[] Frames(V3[] path, bool closed) {
    var frames = new (V3, V3)[path.Length];
    var last = path.Length - 1;
    var side = V3.Zero;
    for (var i = 0; i <= last; i++) {
      var before = i > 0 ? path[i] - path[i - 1] : closed ? path[0] - path[last - 1] : path[1] - path[0];
      var after = i < last ? path[i + 1] - path[i] : closed ? path[1] - path[0] : path[i] - path[i - 1];
      var way = (before.Unit + after.Unit).Unit;
      if (i == 0) side = (Math.Abs(way.Y) < .9 ? V3.Up : new V3(1, 0, 0)).Cross(way);
      side = (side - (way * side.Dot(way))).Unit;
      frames[i] = (side, way.Cross(side));
    }
    return frames;
  }

  /// <summary>
  /// Pulls a section along a path. It can have any shape: <paramref name="radius"/> gets the point of the path and the corner of the section, and
  /// where it is 0 everything comes together in a point. It turns by <paramref name="twist"/> degrees from one point to the next, and a path that
  /// ends where it begins has no ends.
  /// </summary>
  internal static Mesh Sweep(V3[] path, int sides, Func<int, int, double> radius, Paint paint, double twist = 0, bool smooth = true) {
    var closed = (path[0] - path[^1]).Length < 1e-6;
    var frames = Frames(path, closed);
    V3 At(int i, int k) {
      var (sin, cos) = Math.SinCos((k * Math.Tau / sides) + (i * twist * Math.PI / 180));
      return path[i] + (((frames[i].Side * cos) + (frames[i].Up * sin)) * radius(i, k % sides));
    }
    var m = new Mesh();
    void Add(params V3[] corners) {
      V3[] v = [.. corners.Where((p, i) => (p - corners[(i + 1) % corners.Length]).Length > 1e-6)];
      if (v.Length > 2) m.Polys.Add(new Poly(v, paint, smooth));
    }
    for (var i = 0; i + 1 < path.Length; i++) for (var k = 0; k < sides; k++) Add(At(i, k), At(i, k + 1), At(i + 1, k + 1), At(i + 1, k));
    for (var k = 0; k < sides && !closed; k++) {
      Add(At(0, k + 1), At(0, k), path[0]);
      Add(At(path.Length - 1, k), At(path.Length - 1, k + 1), path[^1]);
    }
    return m.Outward();
  }

  /// <summary>A stick with stripes that wind around it, as on a barber's pole: <paramref name="bands"/> of both colors along the path.</summary>
  internal static Mesh Striped(V3[] path, double r, int bands, Paint one, Paint other, int sides = 8) {
    var frames = Frames(path, false);
    V3 At(int band, int k) {
      // The stripes climb by one of each color on their way around.
      var t = Math.Clamp((band + (k * 2.0 / sides)) / bands, 0, 1) * (path.Length - 1);
      var i = Math.Min((int)t, path.Length - 2);
      var (sin, cos) = Math.SinCos(k * Math.Tau / sides);
      return V3.Lerp(path[i], path[i + 1], t - i) + (((V3.Lerp(frames[i].Side, frames[i + 1].Side, t - i).Unit * cos) + (V3.Lerp(frames[i].Up, frames[i + 1].Up, t - i).Unit * sin)) * r);
    }
    var m = new Mesh();
    for (var band = -2; band < bands; band++) for (var k = 0; k < sides; k++) m.Polys.Add(new Poly([At(band, k), At(band, k + 1), At(band + 1, k + 1), At(band + 1, k)], band % 2 == 0 ? one : other, true));
    for (var k = 0; k < sides; k++) {
      m.Polys.Add(new Poly([At(-2, k + 1), At(-2, k), path[0]], one));
      m.Polys.Add(new Poly([At(bands, k), At(bands, k + 1), path[^1]], one));
    }
    return m.Outward();
  }

  /// <summary>Turned on the lathe, from the bottom to the top. A paint goes on until there is another one.</summary>
  internal static Mesh Spun(int sides, Paint paint, params Ring[] profile) =>
    Shapes.Lathe(sides, paint, 0, [.. profile.Select(ring => ring with { P = paint = ring.P ?? paint })]);

  /// <summary>Something turned without its two ends, when they are inside of something else.</summary>
  internal static Mesh Open(this Mesh turned) {
    turned.Polys.RemoveAll(p => p.V.Any(v => Math.Abs(v.X) + Math.Abs(v.Z) < 1e-6));
    return turned;
  }

  /// <summary>
  /// Something laid on top of something else, with its face towards +Z: the side that nobody ever sees isn't there. What stands off, or is larger than
  /// what it lies on, needs a <paramref name="back"/>.
  /// </summary>
  internal static Mesh Layer(IEnumerable<(double X, double Y)> outline, double thick, Paint paint, double bevel, bool back = false) {
    var m = Shapes.Slab([.. outline.Select(p => (p.X, -p.Y))], thick, paint, bevel);
    if (!back) m.Polys.RemoveAll(p => p.Normal.Y < -.9);
    return m.Tip(90);
  }

  /// <summary>A drop, a button or an eye that lies on whatever faces +Z, as high as <paramref name="squash"/> of its radius.</summary>
  internal static Mesh Drop(double r, Paint paint, int sides = 9, int rings = 2, double squash = .4, bool back = false) {
    var m = Shapes.Dome(r, paint, sides, rings, squash);
    if (!back) m.Polys.RemoveAll(p => p.Normal.Y < -.9);
    return m.Tip(90);
  }

  /// <summary>A line that somebody has drawn: thin where the brush came down and where it left.</summary>
  internal static Mesh Stroke(double r, Paint paint, int steps, params V3[] through) {
    var path = Shapes.Curve(steps, through);
    return Shapes.Tube(path, [.. path.Select((_, i) => r * (.30 + (.70 * Math.Pow(Math.Sin(Math.PI * i / (path.Length - 1)), .7))))], paint, 5);
  }

  /// <summary>
  /// The lower edge of a sail that has seen worse. Every tatter begins inside of the cloth, wherever the wind has blown it, so it goes to the same place as
  /// the sail, which has the same width, height and belly.
  /// </summary>
  internal static Mesh Tatters(double w, double h, double belly, int count, Paint cloth, int seed, double shortest = .050, double longest = .110) {
    var (m, dice) = (new Mesh(), new Dice(seed));
    for (var i = 0; i < count; i++) {
      var u = ((i + .5) / count * 2) - 1;
      m.Add(Shapes.Plate(Petal(w / count * 1.12, dice.Range(shortest, longest), .3), .013, cloth, .003).Tip(176)
        .Move(u * w / 2, .012 - (.035 * h * (1 - (u * u))), (belly * (1 - (u * u * .85)) * Math.Sin(Math.PI * .11)) - .008).Wind(p => Math.Clamp((.008 - p.Y) * 6, 0, .6)));
    }
    return m;
  }

  /// <summary>Without the faces that are under the skin of a head.</summary>
  internal static Mesh Worn(this Mesh mesh) {
    mesh.Polys.RemoveAll(p => p.V.All(v => (v - Heads._center).Length < Heads.R - .004));
    return mesh;
  }

  /// <summary>Without the faces that lie on the table, or on whatever is <paramref name="ground"/> high.</summary>
  internal static Mesh Standing(this Mesh mesh, double ground = 1e-4) {
    mesh.Polys.RemoveAll(p => p.V.All(v => v.Y < ground));
    return mesh;
  }

  /// <summary>How far a point of a tileable picture is from the middle of the nearest cell and of the next one, in cells, and which cell that is.</summary>
  internal static (double Near, double Next, int Cell) Cells(double u, double v, int cells, int seed, double order = .1) {
    var (near, next, which) = (9.0, 9.0, 0);
    var (x, y) = (u * cells, v * cells);
    for (var i = -1; i <= 1; i++) {
      for (var j = -1; j <= 1; j++) {
        var (cx, cy) = ((int)Math.Floor(x) + i, (int)Math.Floor(y) + j);
        var cell = ((cx + cells) % cells * 31) + ((cy + cells) % cells * 977) + seed;
        var dice = new Dice(cell);
        var (dx, dy) = (cx + dice.Range(order, 1 - order) - x, cy + dice.Range(order, 1 - order) - y);
        var far = Math.Sqrt((dx * dx) + (dy * dy));
        if (far < near) (near, next, which) = (far, near, cell);
        else if (far < next) next = far;
      }
    }
    return (near, next, which);
  }
}
