using ModelForge.Kit;
using static ModelForge.Kit.Paints;
using static ModelForge.Kit.Shapes;

namespace ModelForge.Models;

/// <summary>
/// From a trunk on two trestles to the pride of the woods: a roof, a round blade, a crane for what nobody can lift, a loft, a brook that
/// turns the wheel, a kiln that dries the boards, and in the end a tower with the blades that have seen it all.
/// </summary>
public static partial class Workshops {
  private static Mesh Sawmill(int level, Model plan) {
    var m = new Mesh();
    // The shed: where it stands, and how large it is by now. From the sixth level on the wheel needs the right side.
    var (w, d) = (At(level, .300, .420, .540, .560, .580, .560), At(level, .230, .300, .350, .360, .370));
    var (eaves, rise) = (At(level, 0, .235, .275, .285, .295), At(level, 0, .115, .135, .140, .145));
    var (x0, z0) = (level < 6 ? -.030 : -.070, At(level, -.150, -.140, -.140, -.135));
    var front = z0 + (d / 2);

    // A trodden place first, stone when it's worth it.
    if (level >= 3) m.Add(Box(w + .050, .028, d + .170, Granite, .008).Move(x0, 0, z0 + .065));
    else m.Add(Slab([.. Circle(1, 11).Select((p, i) => (p.X * w * (.56 + (i % 3 * .05)), p.Y * (d + .100) * (.52 + (i % 2 * .06))))], .012, Mud.Light, .004).Move(x0, 0, z0 + .055));

    if (level == 1) {
      // A bit of cloth on four sticks.
      foreach (var (x, z, h) in ((double, double, double)[])[(-.140, -.100, .268), (.140, -.100, .268), (-.142, .100, .196), (.142, .100, .196)]) m.Add(Stick((x0 + (x * 1.04), 0, z0 + (z * 1.05)), (x0 + x, h, z0 + z), .009));
      m.Add(Awning(.330, .250, .280, .196, 5).Move(x0, 0, z0));
    }
    else {
      var (px, pz) = ((w / 2) - .035, (d / 2) - .030);
      foreach (var x in (double[])[-px, px]) foreach (var z in (double[])[-pz, pz]) m.Add(Post(x0 + x, z0 + z, eaves, .034), Beam((x0 + x, eaves - .075, z0 + z), (x0 + (x * .74), eaves - .004, z0 + z), .018, bevel: 0));
      m.Add(Block(w - .030, .026, .030, Walnut, .004).Move(x0, eaves, z0 + pz), Block(w - .030, .026, .030, Walnut, .004).Move(x0, eaves, z0 - pz));
      m.Add(StripedRoof(w + .040, rise, d + .040, level == 2 ? 3 : 4).Move(x0, eaves + .008, z0));
    }

    // What it's all about, out in front where there is light: a trunk, and something that cuts it.
    var bench = front + .030;
    if (level < 3) {
      foreach (var x in (double[])[-.105, .095]) foreach (var s in (int[])[-1, 1]) m.Add(Beam((x0 + x, 0, bench + (s * .060)), (x0 + x, .120, bench - (s * .030)), .017, Oak, 0));
      m.Add(Log(.340, .036, Mud).Move(x0 - .010, .122, bench), BowSaw().Scale(level == 1 ? 1 : 1.15).Tip(6).Move(x0 + .030, .138, bench + .006));
    }
    else {
      m.Add(Box(.400, .072, .096, Oak, .007).Move(x0 - .020, .026, bench), Log(.300, .040, Mud).Move(x0 - .080, .136, bench), Blade(.112).Move(x0 + .115, .150, bench + .026), Block(.020, .100, .020, Walnut, .003).Move(x0 + .115, .100, bench + .050));
    }

    // Trunks that wait, on the left, and boards that are ready, in front.
    m.Add(Logs(At(level, 1, 2, 3, 3, 3, 4), At(level, .200, .200, .200, .200, .210, .220, .230), At(level, .034, .034, .031)).Turn(90).Move(-.320, 0, At(level, .110, .150, .215, .225, .230, .235)));
    m.Add(Boards(At(level, 2, 3, 4, 5, 6, 6, 7, 8), .270, .070, seed: 4).Move(At(level, .020, .010, -.020, -.020, -.010, -.030), 0, At(level, .130, .185, .250, .265, .275, .285)));
    if (level >= 5) m.Add(Boards(level - 2, .190, .066, seed: 9).Turn(84).Move(.225, 0, .255));
    m.Add(Rock(.042 + (level * .003), .016 + (level * .004), .040 + (level * .003), 12, 4, Birch, .003, .1, 0).Move(x0 + At(level, .120, .150, .215), level < 3 ? .008 : .026, bench + At(level, .020, .030, .010)));

    if (level >= 4) m.Add(LogCrane(At(level, 0, 0, 0, .560, .580, .600)).Move(-.385, 0, -.010));
    if (level >= 5) m.Add(Attic(level, w, d).Move(x0, eaves + .008, z0));
    if (level >= 6) m.Add(WaterWheel());
    if (level >= 7) {
      var kiln = At(level, 0, 0, 0, 0, 0, 0, .760, .800);
      m.Add(Box(.130, .160, .110, Brick.Shade, .008).Move(-.120, 0, -.370), Chimney(.094, kiln, Brick, GlowLava).Move(-.120, 0, -.370));
      foreach (var y in (double[])[.50, .74]) m.Add(Box(.094 * (1.06 - (y * .26)), .014, .094 * (1.06 - (y * .26)), Iron, 0).Move(-.120, y * kiln, -.370));
      plan.Socket("smoke", (-.120, kiln + .024, -.370));
      m.Add(DryingRack().Move(-.120, 0, .365));
    }
    return m;
  }

  /// <summary>Round saw blade in the plane of X and Y, with a brass hub.</summary>
  private static Mesh Blade(double r, int teeth = 12, double thick = .012, Paint? steel = null) => Mesh.Of(
    Plate(Star(teeth, r, r * .82), thick, steel ?? Steel, .003), Lathe(8, Brass, .002, (r * .24, 0), (r * .22, thick * 1.6)).Tip(90), Lathe(8, Brass, .002, (r * .24, 0), (r * .22, thick * 1.6)).Tip(-90));

  /// <summary>Blade in a wooden frame, for two people who get along.</summary>
  private static Mesh BowSaw() => Mesh.Of(
    Block(.008, .026, .200, Steel, 0), Stick((0, .010, -.096), (0, .112, -.084), .008, Oak), Stick((0, .010, .096), (0, .112, .084), .008, Oak), Stick((0, .092, -.088), (0, .092, .088), .006, Birch));

  /// <summary>Mast with a jib that swings over the pile, and a trunk on the hook.</summary>
  private static Mesh LogCrane(double h) {
    V3 top = (0, h - .010, 0), tip = (.030, h + .012, .315);
    var m = Mesh.Of(Box(.074, .030, .080, Granite, .006), Post(0, 0, h + .020, .036), Beam((0, h - .010, -.085), tip, .026), Beam((0, h - .200, 0), V3.Lerp(top, tip, .60), .020, bevel: 0), Ball(.019, Gold, 7, 5).Lift(h + .042));
    // The stone at the other end keeps the balance.
    m.Add(Box(.050, .062, .050, Stone, .007).Move(0, h - .066, -.080));
    var hook = h - .155;
    m.Add(Stick(tip, (tip.X, hook, tip.Z), .004, Cream, 4), Stick((tip.X, hook, tip.Z), (tip.X + .050, hook - .048, tip.Z + .012), .0035, Cream, 4), Stick((tip.X, hook, tip.Z), (tip.X - .050, hook - .048, tip.Z - .012), .0035, Cream, 4));
    return m.Add(Log(.180, .036, Mud).Turn(-14).Move(tip.X, hook - .078, tip.Z));
  }

  /// <summary>Second roof on top of the first, with a row of windows; at the end a tower comes out of it.</summary>
  private static Mesh Attic(int level, double w, double d) {
    const double FLOOR = .060, WALL = .116;
    var (lw, ld) = (w * .54, d * .50);
    var m = Mesh.Of(Box(lw, FLOOR + WALL, ld, Birch, .006), Block(lw + .010, .016, ld + .010, Walnut, .003).Lift(FLOOR + WALL - .010));
    for (var i = 0; i < 3; i++) m.Add(Block(.014, WALL, ld + .008, Walnut, 0).Move((i - 1) * (lw - .014) / 2, FLOOR + (WALL / 2), 0));
    foreach (var s in (int[])[-1, 1]) m.Add(Pane(.052, .052).Move(s * lw * .25, FLOOR + .056, ld / 2));
    m.Add(Pane(.052, .052).Turn(90).Move(lw / 2, FLOOR + .056, 0));
    m.Add(StripedRoof(lw + .070, .105, ld + .070, 2).Lift(FLOOR + WALL));
    if (level < LEVELS) return m;
    // The tower, and the best blades there have ever been on the two sides that everybody sees.
    const double FOOT = .215, HIGH = .285, W = .168;
    m.Add(Box(W, HIGH, W, Birch, .007).Lift(FOOT), Block(W + .014, .020, W + .014, Walnut, .004).Lift(FOOT + HIGH - .006), Block(W + .010, .016, W + .010, Walnut, .003).Lift(FOOT + .082));
    foreach (var (x, z) in ((int, int)[])[(1, 1), (-1, 1), (1, -1)]) m.Add(Box(.018, HIGH, .018, Walnut, 0).Move(x * W * .47, FOOT, z * W * .47));
    m.Add(Pyramid(W + .078, .140, W + .078, Tint, .010, .010).Lift(FOOT + HIGH), Streamer(.110, .120, .066).Lift(FOOT + HIGH + .124));
    return m.Add(Fronts(() => Blade(.076, 12, .018), W / 2, 0, FOOT + .186));
  }

  /// <summary>A brook on stilts comes in from behind and falls on the wheel at the right side of the mill.</summary>
  private static Mesh WaterWheel() {
    const double X = .335, Z = -.115, R = .168, HUB = .188;
    var m = Mesh.Of(Box(.154, .030, .410, Granite, .007).Move(X, 0, Z - .030), Box(.108, .033, .360, Sea, 0).Move(X, 0, Z - .030));
    // Wheel: two rims, a paddle for every spoke.
    var wheel = new Mesh();
    foreach (var side in (double[])[-.034, .034]) wheel.Add(Torus(R, .013, Oak, 16, 4).Smooth(false).Roll(90).Move(side, 0, 0));
    for (var i = 0; i < 8; i++) wheel.Add(Mesh.Of(Block(.080, .046, .011, Oak.Light, 0).Lift(R), Block(.022, R, .016, Walnut, 0).Lift(R / 2)).Tip((i * 45) + 11));
    m.Add(wheel.Add(Lathe(8, Iron, .003, (.028, -.052), (.028, .052)).Roll(90)).Move(X, HUB, Z));
    // The channel, and what falls out of it.
    var y = HUB + R + .046;
    m.Add(Box(.078, .012, .330, Oak, .003).Move(X, y, Z - .150), Box(.012, .038, .330, Oak, .003).Move(X - .036, y, Z - .150), Box(.012, .038, .330, Oak, .003).Move(X + .036, y, Z - .150), Box(.060, .024, .326, Sky, 0).Move(X, y + .004, Z - .150));
    foreach (var s in (int[])[-1, 1]) m.Add(Beam((X + (s * .030), 0, Z - .285), (X + (s * .026), y, Z - .285), .016, bevel: 0));
    m.Add(Tube([(X, y + .016, Z + .010), (X, y + .004, Z + .052), (X, y - .060, Z + .086), (X, y - .130, Z + .094)], [.020, .024, .024, .016], Sky.Light, 6));
    return m.Add(Rock(.040, .018, .030, 10, 6, Snow, 0, .1, 0).Move(X, .030, Z + .100), Rock(.026, .014, .022, 9, 8, Snow, 0, .1, 0).Move(X - .016, .030, Z + .060));
  }

  /// <summary>Boards standing with their heads together, so that the wind goes through.</summary>
  private static Mesh DryingRack() {
    var m = new Mesh();
    for (var i = 0; i < 5; i++) foreach (var s in (int[])[-1, 1]) m.Add(Beam((((i - 2) * .034) + (s * .004), 0, s * .042), (((i - 2) * .034) + (s * .004), .190 + (i % 2 * .014), s * -.006), .022, i % 2 == 0 ? Birch : Birch.Light, 0));
    return m;
  }
}
