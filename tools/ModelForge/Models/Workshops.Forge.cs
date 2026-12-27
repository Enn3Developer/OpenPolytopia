using ModelForge.Kit;
using static ModelForge.Kit.Paints;
using static ModelForge.Kit.Shapes;
using static ModelForge.Models.Parts;

namespace ModelForge.Models;

/// <summary>
/// From a fire behind a windscreen, with an anvil next to it, to a foundry: a furnace, a hall, bellows, a second chimney, a crane that pours
/// what glows, and a tower that never goes out.
/// </summary>
public static partial class Workshops {
  private static Mesh Forge(int level, Model plan) {
    var m = new Mesh();
    if (level == 1) m.Add(Slab([.. Circle(1, 11).Select((p, i) => (p.X * (.290 + (i % 3 * .016)), p.Y * (.255 + (i % 2 * .020))))], .012, Mud, .004));
    else m.Add(Box(At(level, 0, .500, .640, .680, .760, .790), .030, At(level, 0, .460, .560, .600, .700, .740), Granite, .009).Move(At(level, 0, .010, 0, .010, .015), 0, .010));

    var (fx, fz) = (-.130, -.120);
    if (level == 1) m.Add(FirePit().Move(-.090, .010, -.060), Windscreen());
    else {
      var (k, top) = (At(level, 0, .80, 1.0, 1.04, 1.06), At(level, 0, .430, .550, .610, .640, .660, .690, .740));
      m.Add(Furnace(k, top).Move(fx, .028, fz));
      plan.Socket("smoke", (fx, top + .034, fz));
    }

    // Where the smith is out of the rain.
    if (level is 2 or 3) {
      var (w, d) = (level == 2 ? .230 : .290, level == 2 ? .270 : .350);
      var (x, z) = (.040 + (w / 2), level == 2 ? -.075 : -.090);
      m.Add(Awning(d, w, level == 2 ? .300 : .350, level == 2 ? .222 : .286, level == 2 ? 3 : 5).Turn(90).Move(x, 0, z));
      foreach (var s in (int[])[-1, 1]) m.Add(Post(x + (w * .44), z + (s * d * .42), level == 2 ? .222 : .286, .024));
      m.Add(Post(.055, z + (d * .42), level == 2 ? .290 : .338, .024));
    }
    else if (level >= 4) m.Add(Hall(level, plan));
    if (level is 3 or 4) m.Add(Box(.110, .100, .190, Oak, .007).Move(.215, .028, -.110), Sword(.200, .044).Tip(84).Turn(8).Move(.212, .142, -.200));

    // The anvil is the heart of it, whatever happens around it.
    m.Add(Anvil(At(level, 1.10, 1.15, 1.20, 1.25, 1.25)).Move(At(level, .115, .080, .085, .085), At(level, .010, .028), At(level, .090, .200, .205, .235, .260, .265)));
    m.Add(Heap(Ink, .040 + (level * .006), 3).Move(At(level, -.225, -.190, -.265, -.290, -.290, -.185), At(level, .006, .026), At(level, .085, .165, .200, .215, .200, .300)));
    m.Add(Tub().Move(At(level, -.055, -.060, -.120, -.130, .325), At(level, .008, .028), At(level, .185, .195, .215, .245, .290)));
    if (level >= 3) m.Add(Ingots(At(level, 0, 0, 2, 3, 3, 4, 5, 5)).Move(At(level, 0, 0, .250, .255, .215, .215), .028, At(level, 0, 0, .185, .215, .300, .305)));

    if (level >= 4) m.Add(Bellows().Move(At(level, 0, 0, 0, -.330, -.330, -.338), .028, At(level, 0, 0, 0, -.030, -.055, -.115)));
    if (level >= 6) m.Add(PouringCrane(At(level, 0, 0, 0, 0, 0, .500, .520, .540)).Move(-.348, .026, .050));
    if (level >= 7) {
      var h = level == 7 ? .790 : .900;
      m.Add(BlastFurnace(h, level == LEVELS).Move(-.030, 0, -.300), Tube([(-.045, .470, -.270), (-.090, .490, -.200), (-.126, .440, -.150)], [.026, .026, .026], Iron, 7));
      plan.Socket("smoke_3", (-.030, h + .040, -.300));
    }
    if (level == LEVELS) {
      // What the furnace gives runs straight into the moulds.
      m.Add(Box(.034, .004, .150, GlowLava, 0).Move(fx, .029, .090), Block(.012, .014, .150, Iron, 0).Move(fx - .024, .034, .090), Block(.012, .014, .150, Iron, 0).Move(fx + .024, .034, .090));
    }
    return m;
  }

  private static Mesh FirePit() {
    var m = Mesh.Of(Lathe(8, GlowLava, 0, (.066, .002), (.040, .022)).Smooth(false), Rock(.040, .066, .040, 14, 4, GlowFire, 0).Lift(.062), Rock(.022, .046, .022, 11, 6, GlowLava, 0).Move(.012, .074, .012));
    for (var i = 0; i < 8; i++) m.Add(Rock(.029, .024, .026, 10, i, i % 3 == 0 ? Stone.Light : Stone, .003).Move(0, .012, .086).Turn(i * 45));
    foreach (var a in (double[])[20, 95, 160]) m.Add(Block(.108, .020, .020, Walnut, 0).Turn(a).Lift(.028));
    return m;
  }

  /// <summary>Two strips of cloth between three poles, on the side where the wind comes from.</summary>
  private static Mesh Windscreen() {
    var m = new Mesh();
    foreach (var turned in (bool[])[false, true]) {
      var wall = new Mesh();
      for (var i = 0; i < 4; i++) {
        double x0 = -.255 + (i * .094), x1 = x0 + .094, sag = (i is 0 or 3 ? .010 : .022) * .8;
        double Top(double x) => .205 - (.026 * Math.Sin(Math.PI * (x + .255) / .376));
        wall.Add(Plate([(x0, .028), (x1, .028), (x1, Top(x1)), (x0, Top(x0))], .012, i % 2 == 0 ? Tint : Cream, .003).Move(0, 0, sag * .4));
      }
      m.Add(turned ? wall.Turn(90).Move(-.262, 0, -.142) : wall.Move(0, 0, -.262));
    }
    // The second strip runs from the corner towards the left.
    foreach (var (x, z, h) in ((double, double, double)[])[(-.262, -.262, .236), (.124, -.262, .222), (-.262, .118, .222)]) m.Add(Peg(.010, h, Walnut, 0, 6).Move(x, 0, z), Ball(.014, Brass, 6, 4).Move(x, h, z));
    return m;
  }

  /// <summary>Tapered mass of stone with a mouth full of fire; <paramref name="top"/> is how high its chimney goes.</summary>
  private static Mesh Furnace(double k, double top) {
    var m = Mesh.Of(Box(.300, .230, .270, Stone, .015, .232, .204), Block(.262, .020, .236, Granite.Shade, .005).Lift(.152));
    m.Add(Mesh.Of(Plate([(-.064, 0), (.064, 0), (.064, .072), (.036, .114), (-.036, .114), (-.064, .072)], .024, GlowFire, 0), Plate([(-.030, .004), (.030, .004), (.018, .058), (0, .078), (-.020, .050)], .030, GlowPearl, 0),
      Plate([(-.090, -.012), (-.064, -.012), (-.064, .072), (-.036, .114), (.036, .114), (.064, .072), (.064, -.012), (.090, -.012), (.090, .084), (.052, .142), (-.052, .142), (-.090, .084)], .036, Iron, .004)).Tip(-6).Move(0, .030, .130));
    foreach (var (x, y, z) in ((double, double, double)[])[(-.120, .080, .090), (.112, .130, .060), (.104, .056, .100), (.125, .090, -.040)]) m.Add(Rock(.030, .024, .026, 10, (int)(y * 100), Stone.Light, .003).Move(x, y, z));
    var foot = .225 * k;
    return m.Scale(k).Add(Chimney(.136 * k, top - .028 - foot, Stone, GlowLava).Lift(foot));
  }

  /// <summary>Anvil on a stump, with something on it that is still too hot to touch, and the hammer.</summary>
  private static Mesh Anvil(double k) => Mesh.Of(
    Lathe(9, Mud, .005, (.060, 0), (.052, .070)).Repaint((_, n, p) => n.Y > .9 ? Birch : p), Box(.070, .030, .050, Iron, .005, .052, .038).Lift(.070),
    Hull(Iron.Light, .006, (-.062, .098, -.030), (-.062, .098, .030), (.050, .098, -.030), (.050, .098, .030), (-.062, .130, -.030), (-.062, .130, .030), (.050, .130, -.030), (.050, .130, .030), (.116, .124, 0)),
    Block(.022, .012, .120, GlowFire, 0).Turn(32).Move(-.008, .1345, 0), Mesh.Of(Peg(.008, .112, Oak, 0, 5), Block(.056, .032, .032, Iron, .004).Lift(.112)).Turn(20).Roll(-33).Move(-.122, 0, .040)).Scale(k);

  private static Mesh Tub() => Mesh.Of(Barrel(.044, .080), Lathe(8, Sea, 0, (.034, .082), (0, .084)));

  /// <summary>Heap of something black, or bright, that comes by the cart.</summary>
  private static Mesh Heap(Paint paint, double r, int seed) => Mesh.Of(Rock(r, r * .72, r * .90, 15, seed, paint, .003, .14, 0), Rock(r * .5, r * .36, r * .5, 10, seed + 4, paint, .002, .14, 0).Move(r * .85, 0, r * .5));

  /// <summary>Bars of steel, crosswise.</summary>
  private static Mesh Ingots(int rows) {
    var m = new Mesh();
    for (var row = 0; row < rows; row++) for (var i = 0; i < 3; i++) m.Add(Box(.026, .018, .096, i % 2 == 0 ? Steel : Steel.Shade, .003, .020, .090).Move((i - 1) * .032, 0, 0).Turn(row % 2 * 90).Lift(row * .019));
    return m;
  }

  /// <summary>Leather lungs as big as a cow, with a beam to pump them.</summary>
  private static Mesh Bellows() {
    var m = Mesh.Of(Hull(Brick.Shade, .004, (-.050, .050, .070), (.050, .050, .070), (-.050, .148, .070), (.050, .148, .070), (-.016, .078, -.090), (.016, .078, -.090), (-.016, .104, -.090), (.016, .104, -.090)));
    foreach (var (y, tip) in ((double, double)[])[(.044, 0), (.144, 9)]) m.Add(Slab([(-.058, .078), (.058, .078), (.058, 0), (.018, -.092), (-.018, -.092), (-.058, 0)], .013, Oak, .003).Tip(tip).Move(0, y, 0));
    m.Add(Tube((0, .090, -.084), (0, .090, -.150), .013, Iron, 6));
    foreach (var s in (int[])[-1, 1]) m.Add(Post(s * .050, .052, .050, .018, foot: 0));
    return m.Add(Beam((0, .150, .040), (.004, .214, .112), .015, Walnut, 0)).Turn(-65);
  }

  /// <summary>Roof on four posts at first, a real house with fire in its windows later.</summary>
  private static Mesh Hall(int level, Model plan) {
    const double X = .200, Z = -.115, W = .300;
    var (length, eaves) = (At(level, 0, 0, 0, .380, .420, .430), At(level, 0, 0, 0, .245, .250, .262));
    var m = new Mesh();
    foreach (var x in (int[])[-1, 1]) foreach (var z in (int[])[-1, 1]) m.Add(Post(x * ((W / 2) - .024), z * ((length / 2) - .024), eaves, .032, foot: .028));
    if (level >= 5) {
      m.Add(Box(W - .050, eaves - .014, length - .050, Stone.Light, .008).Lift(.028), Box(W - .036, .060, length - .036, Stone, .006).Lift(.028));
      // An open gate towards the front, and windows on the side.
      m.Add(Plate([(-.064, 0), (.064, 0), (.064, .110), (.034, .150), (-.034, .150), (-.064, .110)], .020, GlowLava, 0).Move(0, .034, (length / 2) - .024), Block(.156, .022, .030, Walnut, .004).Move(0, .198, (length / 2) - .020));
      foreach (var s in (int[])[-1, 1]) m.Add(Box(.020, .160, .028, Walnut, .003).Move(s * .072, .030, (length / 2) - .020), Pane(.050, .058, GlowFire).Turn(90).Move((W / 2) - .024, .150, s * length * .20));
      m.Add(Chimney(.074, .250, Brick, GlowLava).Move(.070, eaves + .030, -(length * .28)));
      plan.Socket("smoke_2", (X + .070, eaves + .300, Z - (length * .28)));
    }
    m.Add(StripedRoof(length + .050, .125, W + .050, 4).Turn(90).Lift(eaves + .022));
    if (level >= 5) m.Add(Mesh.Of(Buckler(.058), Sword(.150, .034).Roll(48).Move(-.052, -.046, -.010), Sword(.150, .034).Roll(-48).Move(.052, -.046, -.010)).Turn(90).Move((W / 2) + .010, .150, 0));
    if (level == LEVELS) {
      // A golden anvil on the ridge: this is where the best swords come from.
      var sign = Plate([(-.060, 0), (.060, 0), (.052, .022), (.026, .030), (.026, .052), (.066, .060), (.128, .092), (.062, .104), (-.074, .104), (-.074, .072), (-.028, .052), (-.028, .030), (-.052, .022)], .042, Gold, .008);
      m.Add(sign.Scale(1.15).Turn(38).Move(.004, eaves + .150, (length / 2) - .060), Streamer(.180, .130, .070).Move(0, eaves + .140, -(length / 2) + .020));
    }
    return m.Move(X, 0, Z);
  }

  /// <summary>Crane that empties a pot of molten metal into a mould, in the left corner of the yard.</summary>
  private static Mesh PouringCrane(double h) {
    V3 tip = (.012, h + .010, .205);
    var m = Mesh.Of(Box(.080, .026, .080, Iron, .006), Box(.036, h, .036, Walnut, .004).Lift(.010), Beam((-.004, h - .022, -.090), tip, .028), Beam((0, h - .190, 0), V3.Lerp((0, h, 0), tip, .62), .021, bevel: 0), Ball(.018, Gold, 7, 5).Lift(h + .022));
    m.Add(Box(.052, .058, .052, Iron, .006).Move(-.004, h - .082, -.084));
    // The pot is tipped, the metal is on its way.
    m.Add(Stick(tip, (tip.X, h - .165, tip.Z), .0045, Iron, 4), Mesh.Of(Lathe(9, Iron, .004, (.034, 0), (.056, .030), (.054, .074)), Lathe(9, GlowFire, 0, (.046, .076), (0, .078)), Tube([(-.056, .050, 0), (-.050, .104, 0), (0, .122, 0), (.050, .104, 0), (.056, .050, 0)], [.006], Iron, 4)).Tip(16).Move(tip.X, h - .280, tip.Z));
    m.Add(Tube([(tip.X, h - .222, tip.Z + .056), (tip.X, h - .262, tip.Z + .076), (tip.X, .024, tip.Z + .080)], [.013, .012, .010], GlowFire, 6));
    return m.Add(Box(.110, .030, .090, Iron, .005).Move(tip.X, 0, tip.Z + .082), Box(.084, .033, .064, GlowLava, 0).Move(tip.X, 0, tip.Z + .082));
  }

  /// <summary>Round tower with iron hoops that never goes out. In the end it wears the colors of who has paid for it.</summary>
  private static Mesh BlastFurnace(double h, bool banner) {
    var m = Mesh.Of(Lathe(10, Stone, .007, (.128, 0), (.112, h * .34), (.122, h * .42), (.080, h * .88), (.096, h * .92), (.094, h)).Smooth(false), Lathe(10, GlowFire, 0, (.074, h + .001), (.030, h + .014)).Smooth(false));
    foreach (var (y, r) in ((double, double)[])[(.40, .127), (.60, .110), (.78, .094), (.955, .099)]) m.Add(Lathe(10, Iron, .003, (r, (y * h) - .010), (r, (y * h) + .010)).Smooth(false));
    if (!banner) {
      foreach (var a in (double[])[18, 54]) m.Add(Block(.026, .040, .014, GlowLava, 0).Move(0, h * .69, .098).Turn(a));
      return m;
    }
    m.Add(Mesh.Of(Block(.112, .016, .020, Gold, .003), Plate([(-.046, 0), (.046, 0), (.046, -.210), (0, -.252), (-.046, -.210)], .012, Tint, .003), Plate(Star(5, .034, .016), .020, Gold, .003).Move(0, -.090, 0)).Tip(-6).Move(0, h * .86, .097).Turn(45));
    for (var i = 0; i < 6; i++) m.Add(Box(.036, .034, .026, Stone.Light, .004).Move(0, h - .004, .084).Turn((i * 60) + 15));
    return m;
  }
}
