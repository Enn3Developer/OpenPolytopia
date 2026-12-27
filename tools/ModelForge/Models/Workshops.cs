using ModelForge.Kit;
using static ModelForge.Kit.Paints;
using static ModelForge.Kit.Shapes;
using static ModelForge.Models.Parts;

namespace ModelForge.Models;

/// <summary>
/// The four workshops that get better the more there is around them, from level 1 to 8. Whatever is there at one level is still there at
/// the next, a little bigger, and something new stands next to it: the change has to look like growth, and to be seen from the other
/// side of the table by the outline alone. Tall things keep to the back corner (-X -Z), so that they hide nothing of their own.
/// <para>
/// Where the game hangs something: <c>socket_sails</c> and <c>socket_sails_2</c> are the hubs of a windmill, and <c>socket_smoke</c>,
/// <c>socket_smoke_2</c>… the tops of the chimneys that are in use.
/// </para>
/// </summary>
public static partial class Workshops {
  private const int LEVELS = 8;

  public static IEnumerable<Model> All() {
    foreach (var (name, build) in ((string, Func<int, Model, Mesh>)[])[("sawmill", Sawmill), ("windmill", Windmill), ("forge", Forge), ("market", Market)]) {
      for (var level = 1; level <= LEVELS; level++) {
        // The sockets are found while building: they go on a model of their own first.
        var plan = new Model("", new Mesh());
        // A mill has its back to the light: washes as dark as those of the others would make its tower gray.
        var model = new Model($"buildings/{name}_{level}", build(level, plan)) { Wades = true, Wash = name == "windmill" ? .72 : 1 };
        foreach (var (socket, at, scale, _) in plan.Sockets) model.Socket(socket, at, scale);
        yield return model;
      }
    }
    yield return new Model("buildings/windmill_sails_big", BigSails()) { Grounded = false, Wash = .5 };
  }

  /// <summary>Something for every level, from the first to the last.</summary>
  private static T At<T>(int level, params T[] values) => values[Math.Min(level, values.Length) - 1];

  // Joinery -----------------------------------------------------------------------------------------------------------------------

  /// <summary>Square post with its foot at a point of the ground.</summary>
  private static Mesh Post(double x, double z, double h, double w = .030, Paint? wood = null, double foot = .010) => Box(w, h, w, wood ?? Walnut, .004).Move(x, foot, z);

  /// <summary>Square timber from one point to another.</summary>
  private static Mesh Beam(V3 from, V3 to, double w = .024, Paint? wood = null, double bevel = .004) => Box(w, (to - from).Length, w, wood ?? Walnut, bevel).Aim(to - from).Move(from);

  /// <summary>Thin things have no edges worth painting: from where one sits they would only cost.</summary>
  private static Mesh Stick(V3 from, V3 to, double r = .007, Paint? wood = null, int sides = 5) => Tube(from, to, r, wood ?? Walnut, sides);

  /// <summary>Gabled roof in the stripes of the owner: ridge along X, eaves at y = 0, a beam on top.</summary>
  private static Mesh StripedRoof(double w, double h, double d, int stripes, Paint? ridge = null, Paint? cloth = null, Paint? stripe = null) {
    var m = Mesh.Of(Gable(w, h, d, cloth ?? Tint, .012), Block(w + .016, .022, .032, ridge ?? Walnut, .005).Lift(h + .001));
    var step = w / (stripes + .30);
    for (var i = 0; i < stripes; i++) {
      var x = (i - ((stripes - 1) / 2.0)) * step;
      foreach (var s in (int[])[-1, 1]) m.Add(Slope(x, step * .44, h, s * d / 2, .0045, stripe ?? Cream));
    }
    return m;
  }

  /// <summary>One plank lying on a slope that goes from the eaves at z to the ridge at z = 0.</summary>
  private static Mesh Slope(double x, double w, double h, double z, double thick, Paint paint) {
    V3 eave = (x, 0, z), top = (x, h, 0), up = (0, Math.Abs(z), Math.Sign(z) * h);
    var (n, side) = (up.Unit * thick, new V3(w / 2, 0, 0));
    V3 a = V3.Lerp(eave, top, .035), b = V3.Lerp(eave, top, .93);
    return Hull(paint, 0, a - side - n, a + side - n, b - side - n, b + side - n, a - side + n, a + side + n, b - side + n, b + side + n);
  }

  /// <summary>Striped cloth between a high edge at -Z and a low one at +Z, with a scalloped hem.</summary>
  private static Mesh Awning(double w, double d, double high, double low, int stripes, Paint? cloth = null) {
    var m = new Mesh();
    for (var i = 0; i < stripes; i++) {
      double x0 = (-.5 + ((double)i / stripes)) * w, x1 = (-.5 + ((i + 1.0) / stripes)) * w;
      var paint = i % 2 == 0 ? cloth ?? Tint : Cream;
      m.Add(Hull(paint, .003, (x0, high, -d / 2), (x1, high, -d / 2), (x0, high + .014, -d / 2), (x1, high + .014, -d / 2), (x0, low, d / 2), (x1, low, d / 2), (x0, low + .014, d / 2), (x1, low + .014, d / 2)));
      m.Add(Plate([(x0, low + .008), (x0, low - .014), ((x0 + x1) / 2, low - .030), (x1, low - .014), (x1, low + .008)], .009, paint, 0).Move(0, 0, d / 2));
    }
    return m;
  }

  /// <summary>Window with a cross, lit from inside.</summary>
  private static Mesh Pane(double w = .044, double h = .052, Paint? glass = null, Paint? frame = null) => Mesh.Of(
    Block(w * 1.44, h * 1.38, .012, frame ?? Walnut, .002), Block(w, h, .019, glass ?? GlowWindow, 0), Block(w * .15, h * 1.03, .023, frame ?? Walnut, 0), Block(w * 1.03, h * .13, .022, frame ?? Walnut, 0));

  private static Mesh Gate(double w, double h, Paint? wood = null, Paint? frame = null) => Mesh.Of(
    Box(w * 1.32, h * 1.11, .016, frame ?? Walnut, .003), Box(w, h, .024, wood ?? Mud.Shade, .002), Block(w * .92, .010, .028, Iron, 0).Lift(h * .28), Block(w * .92, .010, .028, Iron, 0).Lift(h * .74));

  /// <summary>Repeats what is on the front (+Z) on the side (+X): those are the two that the player sees.</summary>
  private static Mesh Fronts(Func<Mesh> part, double z, double x = 0, double y = 0) => Mesh.Of(part().Move(x, y, z), part().Move(x, y, z).Turn(90));

  /// <summary>Trunk lying along X, sawn at both ends.</summary>
  private static Mesh Log(double length, double r, Paint? bark = null, int sides = 8) {
    var b = bark ?? Oak;
    return Lathe(sides, b, 0, (r, -length / 2), (r, length / 2)).Repaint((_, n, p) => Math.Abs(n.Y) > .9 ? Birch : p).Roll(90);
  }

  /// <summary>Pile of trunks along X, one row less at every step.</summary>
  private static Mesh Logs(int rows, double length, double r) {
    var m = new Mesh();
    for (var row = 0; row < rows; row++) {
      for (var i = 0; i < rows - row; i++) {
        var shift = (((i * 5) + (row * 3)) % 4 - 1.5) * .008;
        m.Add(Log(length, r, ((i + row) % 3) switch { 0 => Oak, 1 => Mud, _ => Oak.Shade }).Move(shift, r + (row * r * 1.74), (i - ((rows - row - 1) / 2.0)) * r * 2.02));
      }
    }
    return m;
  }

  /// <summary>Boards lying along X, one on the other with a hand's breadth in between.</summary>
  private static Mesh Boards(int count, double length, double d, double thick = .017, int seed = 1) {
    var dice = new Dice(seed);
    var m = new Mesh();
    for (var i = 0; i < count; i++) m.Add(Box(length + dice.Jitter(.010), thick, d, i % 2 == 0 ? Birch : Birch.Light, .003).Turn(dice.Jitter(3)).Move(dice.Jitter(.005), i * (thick + .002), 0));
    return m;
  }

  /// <summary>Full sack, tied at the top.</summary>
  private static Mesh Sack(double k = 1, Paint? cloth = null) =>
    Lathe(7, cloth ?? Birch, 0, (.030 * k, 0), (.039 * k, .026 * k), (.028 * k, .054 * k), (.011 * k, .063 * k), (.020 * k, .076 * k)).Smooth(false);

  /// <summary>Brick or stone chimney standing at the origin, narrower at every step, with something burning below.</summary>
  private static Mesh Chimney(double w, double h, Paint wall, Paint? glow = null) => Mesh.Of(
    Box(w, h, w, wall, .008, w * .74, w * .74), Box(w * .98, w * .22, w * .98, Granite.Shade, .005).Lift(h - (w * .02)), Lathe(6, glow ?? Ink.Shade, 0, (w * .30, 0), (w * .26, .006)).Lift(h + (w * .19)));

  /// <summary>Slender pole with a ball on top and a pennant that flies towards +X.</summary>
  private static Mesh Streamer(double h, double w = .110, double tall = .060, Paint? cloth = null) => Mesh.Of(
    Peg(.0065, h, Walnut, 0, 5), Ball(.013, Gold, 6, 4).Lift(h + .006), Plate([(0, 0), (w, tall * .5), (0, tall)], .010, cloth ?? Tint, .002).Wind(p => p.X / w * .8).Move(.004, h - tall - .012, 0));
}
