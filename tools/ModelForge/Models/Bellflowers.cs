using ModelForge.Kit;
using static ModelForge.Kit.Paints;
using static ModelForge.Kit.Shapes;

namespace ModelForge.Models;

/// <summary>
/// What Elyrion see where a ruin lies below a tile that is still face down: its light finds a way out through the gaps, and bellflowers grow in it.
/// The game opens them one after the other, and rings them when somebody runs a finger over them, so each of them is also a model of its own.
/// </summary>
public static class Bellflowers {
  /// <summary>Where each of them grows, how tall and how large it is, and the light in it. They go around the tile, and leave the front open.</summary>
  private static readonly (double X, double Z, double High, double Size, Paint Light, Paint Leaf)[] _flowers = [
    (-.330, .400, .225, .92, GlowSpirit, Teal), (-.428, .090, .300, 1.06, GlowMagic, Pine), (-.420, -.270, .350, 1.00, GlowFrost, Teal), (-.150, -.428, .400, 1.22, GlowMagic, Pine),
    (.210, -.420, .330, .98, GlowSpirit, Teal), (.428, -.130, .285, 1.10, GlowFrost, Pine), (.400, .300, .205, .90, GlowMagic, Teal),
  ];

  public static IEnumerable<Model> All() {
    yield return new Model("terrain/ruin_bells", Whole()) { Reach = .12, Wash = .7 };
    for (var i = 0; i < _flowers.Length; i++) yield return new Model($"fx/bell_{i + 1}", Flower(i)) { Reach = .12, Wash = .7 }.Socket("root", (_flowers[i].X, 0, _flowers[i].Z));
    yield return new Model("fx/bell_light", Light()) { Grounded = false, Wash = 0 };
    yield return new Model("fx/pollen", Pollen()) { Grounded = false, Wash = 0 };
  }

  private static Mesh Whole() {
    var m = new Mesh();
    for (var i = 0; i < _flowers.Length; i++) m.Add(Flower(i));
    return m;
  }

  /// <summary>A pane as large as the tile, that lies on top of it: its material lets the light through along the edges.</summary>
  private static Mesh Light() {
    const double half = .4925, high = .006;
    var m = new Mesh();
    m.Polys.Add(new Poly([(-half, high, -half), (-half, high, half), (half, high, half), (half, high, -half)], GlowPearl));
    return m.FaceUp();
  }

  /// <summary>One flower, in its place on the tile. It bows to the middle.</summary>
  private static Mesh Flower(int index) {
    var (x, z, high, size, light, leaf) = _flowers[index];
    var dice = new Dice(60 + index);
    V3 tip = (0, high * .90, .092 * size);
    var stem = Curve(4, (0, 0, 0), (dice.Range(-.012, .012), high * .46, -.034), (0, high * .93, -.010), (0, high, .046 * size), tip);
    var m = Tube(stem, [.0100, .0095, .0090, .0085, .0080, .0076, .0072, .0068, .0064, .0060, .0058, .0056, .0054, .0052, .0050, .0050, .0050], leaf, 6);
    foreach (var (turn, tall, tilt) in ((double, double, double)[])[(dice.Range(20, 60), .150, 34), (dice.Range(150, 200), .120, 48), (dice.Range(260, 310), .135, 40)]) m.Add(Blade(tall * (.8 + (high * .7)), leaf).Tip(tilt).Turn(turn));
    m.Wind(p => Math.Clamp((p.Y / high * .8) + (p.Z * 2), 0, 1));
    // The bell hangs from the tip, and swings a little more than the stem.
    m.Add(Bell(light, leaf).Scale(size).Tip(-14).Move(tip).Wind(_ => 1));
    return m.Turn(Math.Atan2(-x, -z) * 180 / Math.PI).Move(x, 0, z);
  }

  private static Mesh Blade(double tall, Paint paint) =>
    Plate([(0, 0), (tall * .13, tall * .30), (tall * .11, tall * .66), (0, tall), (-tall * .11, tall * .66), (-tall * .13, tall * .30)], .007, paint.Light, .002).Bend(150);

  /// <summary>Five petals grown together, open below, with the light inside and a drop of it for a clapper.</summary>
  private static Mesh Bell(Paint light, Paint leaf) {
    var m = Lathe(10, light, 0, (0, -.040, GlowPearl), (.022, -.046, GlowPearl), (.0240, -.0880, GlowPearl), (.060, -.122, light.Light), (.0425, -.088, light), (.0385, -.048, light), (.027, -.018, light.Shade), (0, -.002))
      .Map(p => {
        var (r, angle) = (Math.Sqrt((p.X * p.X) + (p.Z * p.Z)), Math.Atan2(p.X, p.Z));
        // The lip is cut in five, and every tip turns up.
        var petal = Math.Sin(angle * 5) * Math.Clamp((-.080 - p.Y) / .042, 0, 1);
        return r < 1e-6 ? p : new V3(p.X * (1 + (petal * .20)), p.Y + (petal * .010), p.Z * (1 + (petal * .20)));
      })
      .Repaint((c, _, p) => p == light && Math.Sin(Math.Atan2(c.X, c.Z) * 5) < 0 ? light.Shade : p);
    return m.Add(Lathe(6, leaf, 0, (.020, -.020), (.015, -.004), (.006, .006)), Tube((0, -.040, 0), (0, -.112, 0), .0035, GlowPearl, 4), Ball(.0135, GlowPearl.Edge, 7, 5).Lift(-.120));
  }

  /// <summary>Dust full of light. How still a grain stands says when it's its turn to rise: the material takes care of the rest.</summary>
  private static Mesh Pollen() {
    var m = new Mesh();
    for (var i = 0; i < 13; i++) {
      var (angle, r) = (i * 2.39996, .10 + (.30 * Math.Sqrt((i + .5) / 13)));
      var turn = (i + .5) / 13;
      m.Add(Ball(.0115, i % 3 == 0 ? GlowPearl : i % 3 == 1 ? GlowMagic : GlowSpirit, 5, 4).Move(Math.Sin(angle) * r, .02, Math.Cos(angle) * r).Wind(_ => turn));
    }
    return m;
  }
}
