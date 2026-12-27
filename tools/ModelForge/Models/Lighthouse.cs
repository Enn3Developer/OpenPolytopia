using ModelForge.Kit;
using static ModelForge.Kit.Paints;
using static ModelForge.Kit.Shapes;
using static ModelForge.Models.Buildings;
using static ModelForge.Models.Parts;

namespace ModelForge.Models;

/// <summary>
/// The lighthouses in the corners of the map have a tile of their own, and a floor for everybody who has found them. So they come in pieces:
/// what they stand on, a foot, as many floors as it takes, and the lantern. The tower stands a little behind the middle of its tile and looks at
/// the front corner (+X +Z), so that whoever comes by has room there, and nothing ever has to step aside.
/// <para>
/// Every piece says where the next one goes: <c>socket_tower</c> on the ground, <c>socket_next</c> on top of the foot and of each floor, and
/// <c>socket_beam</c> in the middle of the lamp.
/// </para>
/// </summary>
public static class Lighthouse {
  /// <summary>Where the foot stands on the rocks and on the green, how high the foot is, and how high every floor.</summary>
  private const double ROCK = .140, GREEN = .052, FOOT = .260, FLOOR = .120, LAMP = .160;
  private const double WALL = .110;
  /// <summary>How far behind the middle of the tile the tower stands, in both directions.</summary>
  private const double BACK = -.110;

  public static IEnumerable<Model> All() => [
    new Model("terrain/lighthouse_rock", Rocks()) { Grounded = false, Reach = .22 }.Socket("tower", (BACK, ROCK, BACK)),
    new Model("terrain/lighthouse_green", Green()) { Wades = true, Reach = .22 }.Socket("tower", (BACK, GREEN, BACK)),
    new Model("buildings/lighthouse_foot", Foot().Turn(45)) { Reach = .2 }.Socket("next", (0, FOOT, 0)),
    new Model("buildings/lighthouse_floor", Floor().Turn(45)) { Grounded = false, Reach = .1, Wash = .7 }.Socket("next", (0, FLOOR, 0)),
    new Model("buildings/lighthouse_top", Top().Turn(45)) { Grounded = false, Reach = .2 }.Socket("beam", (0, LAMP, 0)),
    new Model("fx/lighthouse_beam", Beam()) { Grounded = false, Wash = 0 },
  ];

  // Ground ------------------------------------------------------------------------------------------------------------------------

  /// <summary>An islet with a landing. The waterline is at y = 0, and there is nothing but water in the front corner.</summary>
  private static Mesh Rocks() {
    // What lies on the sea bed first: it decides where the foam goes.
    var reef = Rock(.258, .150, .258, 26, 5, Granite, .012, .09, -.090).Move(-.145, .006, -.145);
    foreach (var (x, z, rx, ry, rz, facets, seed, paint) in ((double, double, double, double, double, int, int, Paint)[])[
      (-.332, -.318, .110, .200, .108, 17, 8, Slate), (-.215, -.366, .080, .112, .070, 14, 12, Granite.Shade), (-.014, -.336, .115, .172, .090, 15, 21, Slate), (.155, -.300, .095, .100, .085, 14, 31, Granite),
      (-.386, -.185, .070, .120, .090, 14, 17, Granite), (-.366, .000, .096, .115, .095, 14, 23, Slate), (.215, -.160, .080, .060, .075, 13, 27, Slate), (-.330, .150, .080, .055, .070, 12, 35, Granite.Shade), (.330, -.345, .058, .045, .050, 11, 41, Slate), (-.408, .285, .045, .030, .040, 11, 44, Granite),
    ]) reef.Add(Rock(rx, ry, rz, facets, seed, paint, .009, .12, -.070).Move(x, 0, z));
    var m = Mesh.Of(reef, Foam(reef.Copy().Lift(WADE), .024).Lift(-WADE));

    // The place where the tower stands, and the steps down to the landing.
    m.Add(Lathe(10, Granite, .007, (.206, .040), (.192, ROCK - .008, Granite.Light), (.184, ROCK)).Smooth(false).Turn(18).Move(BACK, 0, BACK));
    for (var i = 0; i < 5; i++) m.Add(Box(.110, .036, .044, i % 2 == 0 ? Granite.Light : Granite, .004).Move(-.200, .082 - (i * .021), .070 + (i * .036)));
    for (var i = 0; i < 6; i++) m.Add(Box(.126, .013, .034, i % 2 == 0 ? Oak : Oak.Light, .003).Turn((i * 7 % 3) - 1).Move(-.200, .040, .244 + (i * .038)));
    foreach (var s in (int[])[-1, 1]) {
      m.Add(Shapes.Block(.018, .018, .230, Walnut, 0).Move(-.200 + (s * .042), .032, .340));
      foreach (var (z, h) in ((double, double)[])[(.256, .072), (.440, .096)]) m.Add(Lathe(7, Walnut, .003, (.014, -.080), (.013, h)).Smooth(false).Move(-.200 + (s * .063), 0, z));
    }
    m.Add(Torus(.019, .006, Birch, 8, 4).Move(-.137, .066, .440), Barrel(.027, .058).Move(-.300, .070, .040), Tufts(-.392, .098, .030, 3), Tufts(.150, .074, -.262, 5), Tufts(-.262, .105, -.330, 7));
    return m.Add(Gull().Scale(1.25).Turn(20).Move(.008, .162, -.334));
  }

  /// <summary>A round terrace on dry land: a low wall at the back, flagstones around the tower, and grass where nobody walks.</summary>
  private static Mesh Green() {
    const double R = .432, TOP = .026, ARC = .398;
    var m = Lathe(20, Granite, .006, (R + .008, 0, Granite), (R + .004, TOP, Granite.Light)).Smooth(false);
    var dice = new Dice(11);
    foreach (var (r, count) in ((double, int)[])[(.262, 13), (.344, 17), (.426, 21), (.508, 25)]) {
      for (var i = 0; i < count; i++) {
        var a = (i + (count % 4 * .2)) * 360.0 / count;
        var at = new V3(0, 0, r).Rotate((0, 1, 0), a) + new V3(BACK, 0, BACK);
        if ((at with { Y = 0 }).Length > R - .060 || dice.Next() < .22) continue;
        m.Add(Box(r * 5.5 / count, .0050, .064, dice.Next() switch { < .22 => Granite, < .40 => Sand.Light, _ => Cream.Shade }, 0, r * 5.2 / count, .058).Turn(a + dice.Jitter(3)).Move(at.X, TOP - .001, at.Z));
      }
    }
    m.Add(Lathe(10, Granite.Light, .007, (.200, TOP - .004), (.190, GREEN)).Smooth(false).Turn(18).Move(BACK, 0, BACK));
    // The wall goes around the back, and ends in posts with a lamp on each.
    const int PARTS = 9;
    const double OPEN = 104;
    for (var i = 0; i < PARTS; i++) {
      var a = 225 - OPEN + ((i + .5) * 2 * OPEN / PARTS);
      var wide = 2 * (ARC + .024) * Math.Sin(OPEN / PARTS * Math.PI / 180);
      m.Add(Mesh.Of(Box(wide, .066 + (i % 2 * .004), .046, i % 3 == 1 ? Stone.Light : Stone, .006, wide, .040), Shapes.Block(wide + .004, .015, .058, Granite.Light, .004).Lift(.074)).Move(0, 0, ARC).Turn(a));
    }
    foreach (var s in (int[])[-1, 1]) m.Add(Mesh.Of(Box(.072, .112, .072, Granite, .007), Lathe(6, Brass, .002, (.018, .110), (.023, .122, GlowFire), (.023, .154, Brass), (.027, .160), (.006, .184)).Smooth(false)).Move(0, 0, ARC).Turn(225 + (s * (OPEN + 3))));
    foreach (var (x, z, seed) in ((double, double, int)[])[(-.440, .395, 3), (-.395, .440, 4), (.430, -.405, 6), (.392, -.446, 8), (.440, .400, 9), (-.440, -.420, 12), (-.180, .418, 14), (.415, -.150, 15)]) m.Add(Tufts(x, 0, z, seed));
    foreach (var (x, z, p) in ((double, double, Paint)[])[(-.408, .404, Crimson), (.408, -.420, Mustard), (-.425, -.385, Snow), (.420, .428, Rose), (.400, -.400, Crimson)]) m.Add(Peg(.003, .042, Leaf, 0, 4).Move(x, 0, z), Ball(.0125, p, 6, 4).Move(x, .044, z));
    // Somebody comes here every evening to look at the sea.
    return m.Add(Mesh.Of(Shapes.Block(.150, .013, .048, Oak, .003).Lift(.048), Shapes.Block(.150, .040, .010, Oak.Light, .003).Tip(-12).Move(0, .073, -.024), Box(.016, .046, .042, Walnut, 0).Move(-.055, 0, 0), Box(.016, .046, .042, Walnut, 0).Move(.055, 0, 0)).Turn(80).Move(-.310, TOP - .002, .130));
  }

  private static Mesh Tufts(double x, double y, double z, int seed) {
    var dice = new Dice(seed);
    var m = new Mesh();
    for (var i = 0; i < 5; i++) m.Add(Hull(i % 2 == 0 ? Moss : Leaf, 0, (-.008, 0, 0), (.008, 0, 0), (0, 0, .010), (0, .052 * dice.Range(.7, 1.15), .024)).Turn((i * 72) + dice.Jitter(20)).Move(dice.Jitter(.010), 0, dice.Jitter(.010)));
    return m.Wind(p => p.Y * 5).Move(x, y, z);
  }

  /// <summary>It sits on the highest rock and waits for somebody to have fish.</summary>
  private static Mesh Gull() => Mesh.Of(
    Ball(.024, Snow, 9, 6).Scale(.82, .80, 1.45).Tip(-12).Lift(.030), Ball(.0155, Snow, 8, 5).Move(0, .056, .026), Cone(.0055, .018, Pumpkin, 5).Tip(100).Move(0, .054, .038),
    Hull(Stone, .001, (.014, .040, .020), (.020, .026, .016), (.012, .034, -.052), (.021, .036, -.008), (.010, .042, -.010)), Hull(Stone, .001, (-.014, .040, .020), (-.020, .026, .016), (-.012, .034, -.052), (-.021, .036, -.008), (-.010, .042, -.010)),
    Ball(.003, Ink, 5, 3).Move(.0085, .060, .035), Ball(.003, Ink, 5, 3).Move(-.0085, .060, .035), Peg(.003, .016, Pumpkin, 0, 4).Move(.007, 0, 0), Peg(.003, .016, Pumpkin, 0, 4).Move(-.007, 0, 0));

  // Tower: it looks towards +Z, and is turned to the front corner in the end -------------------------------------------------------------------------

  private static Mesh Foot() {
    var m = Mesh.Of(Lathe(12, Granite.Light, .007, (.158, 0), (.150, .036)), Lathe(12, Cream, .004, (.134, .034, Cream), (.122, .150, Crimson), (.113, .240, Cream), (WALL + .008, .242), (WALL + .008, FOOT)));
    m.Add(Door(.060, .092, Walnut).Move(0, .030, .131), Hull(Crimson, .004, (-.052, .148, .118), (.052, .148, .118), (-.052, .140, .166), (.052, .140, .166), (0, .182, .118), (0, .172, .160)));
    for (var i = 0; i < 2; i++) m.Add(Box(.096, .030 - (i * .014), .036, Granite, .004).Move(0, 0, .164 + (i * .024)));
    foreach (var a in (double[])[-90, 90, 180]) m.Add(Window(.032, .040).Move(0, .100, .128).Turn(a));
    return m.Add(Window(.030, .036).Move(0, .206, .116).Tip(0));
  }

  /// <summary>One storey, in the color of whoever has found the way here. Its walls are straight, so it can be made lower when there are many.</summary>
  private static Mesh Floor() {
    var m = Lathe(12, Tint, .003, (WALL + .007, 0, Cream), (WALL + .007, .014, Cream), (WALL, .016, Tint), (WALL, FLOOR - .014, Cream), (WALL + .007, FLOOR - .012, Cream), (WALL + .007, FLOOR));
    foreach (var a in (double[])[0, 90, 180, 270]) m.Add(Window(.034, .042).Move(0, FLOOR * .5, WALL - .001).Turn(a));
    return m;
  }

  private static Mesh Top() {
    // The gallery hangs on brackets around the last wall.
    var m = Mesh.Of(Lathe(12, Cream, .004, (WALL + .006, 0), (WALL - .002, .012), (WALL - .004, .052)), Lathe(12, Iron, .005, (.112, .040), (.158, .062), (.160, .078)), Torus(.153, .0055, Iron, 16, 4).Lift(.136));
    for (var i = 0; i < 12; i++) m.Add(Peg(.0050, .060, Iron, 0, 4).Move(0, .076, .153).Turn((i * 30) + 15));
    // The lamp: whoever is at sea sees nothing else.
    m.Add(Lathe(8, Iron, .003, (.090, .074), (.088, .092)).Smooth(false), Lathe(8, GlowFire, 0, (.081, .090, GlowLava), (.081, .104, GlowFire), (.081, .126, GlowPearl), (.081, .194, GlowFire), (.081, .218)).Smooth(false));
    for (var i = 0; i < 8; i++) m.Add(Peg(.0062, .132, Iron, 0, 4).Move(0, .088, .086).Turn((i * 45) + 22.5));
    m.Add(Lathe(12, Crimson, .006, (.102, .214), (.108, .226), (.078, .272), (.030, .322), (0, .332)), Lathe(12, Cream, .002, (.111, .215), (.111, .225)), Ball(.021, Brass, 9, 6).Lift(.340), Peg(.005, .086, Iron, 0, 5).Lift(.346));
    // Weather vane: a fish, of course.
    return m.Add(Plate([(-.064, .016), (-.040, .002), (-.012, .016), (.026, .018), (.052, .002), (.026, -.014), (-.012, -.012), (-.040, .000), (-.064, -.014)], .009, Gold, .002).Turn(20).Lift(.414), Mesh.Of(Block(.050, .006, .006, Brass, 0), Block(.006, .006, .050, Brass, 0)).Lift(.382));
  }

  /// <summary>
  /// Two sheets of light, one towards +Z and one towards -Z, with the lamp in the origin. How firm a point is says how bright it is here:
  /// it fades along the way and towards the sides. Its strips don't quite touch each other: from afar Godot makes flat things simpler without
  /// asking about their light, but it never takes a point away from an open edge.
  /// </summary>
  private static Mesh Beam() {
    const double FROM = .070, TO = 2.10;
    const int STEPS = 10, SIDES = 6;
    const double GAP = .0002;
    var m = new Mesh();
    double Half(double t) => .034 + (.300 * t);
    double Away(double t) => FROM + ((TO - FROM) * t);
    double Bright(double t, double side) => Math.Pow(1 - t, 1.35) * Math.Pow(Math.Cos(side * Math.PI / 2), 1.2) * Math.Min(1, .35 + (t * 9));
    foreach (var turn in (int[])[0, 180]) {
      var sheet = new Mesh();
      for (var i = 0; i < STEPS; i++) {
        // Closer together near the lamp, where it changes faster.
        double a = Math.Pow((double)i / STEPS, 1.4), b = Math.Pow((i + 1.0) / STEPS, 1.4);
        for (var k = 0; k < SIDES; k++) {
          double s0 = (k * 2.0 / SIDES) - 1, s1 = ((k + 1) * 2.0 / SIDES) - 1, edge = k + 1 < SIDES ? GAP : 0;
          sheet.Polys.Add(new Poly([(s0 * Half(a), 0, Away(a)), (s0 * Half(b), 0, Away(b)), ((s1 * Half(b)) - edge, 0, Away(b)), ((s1 * Half(a)) - edge, 0, Away(a))], GlowWindow) {
            Sway = [1 - Bright(a, s0), 1 - Bright(b, s0), 1 - Bright(b, s1), 1 - Bright(a, s1)],
          });
        }
      }
      m.Add(sheet.Turn(turn));
    }
    return m;
  }
}
