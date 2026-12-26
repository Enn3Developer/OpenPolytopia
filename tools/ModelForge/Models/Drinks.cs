using ModelForge.Kit;
using static ModelForge.Kit.Paints;
using static ModelForge.Kit.Shapes;
using static ModelForge.Kit.Wax;

namespace ModelForge.Models;

/// <summary>
/// What somebody drinks while the others think: one of them stands where otherwise the mug is. They look towards +Z, with the handle on the
/// right. What is hot has a socket for the steam.
/// </summary>
public static class Drinks {
  public static IEnumerable<Model> All() {
    yield return new Model("table/cup_tea", Tea()) { Reach = .18, Wash = .8 }.Socket("steam", (0, .372, 0));
    yield return new Model("table/cup_espresso", Espresso()) { Reach = .14, Wash = .8 }.Socket("steam", (0, .262, 0));
    yield return new Model("table/glass_lemonade", Lemonade()) { Reach = .18, Wash = .8 };
    yield return new Model("table/stein", Stein()) { Reach = .18, Wash = .8 };
  }

  private static V3 Around(double degrees, double r, double y) {
    var (sin, cos) = Math.SinCos(degrees * Math.PI / 180);
    return (sin * r, y, cos * r);
  }

  // Tea ------------------------------------------------------------------------------------------------------------------

  private static Mesh Tea() {
    var m = Mesh.Of(
      // Saucer.
      Lathe(32, Cream, 0, (.200, 0, Cream.Shade), (.215, .010, Cream), (.330, .026), (.448, .068, Teal), (.462, .080, Teal.Light), (.452, .086, Teal), (.425, .078, Cream), (.300, .040), (.200, .034), (0, .034)),
      // Cup: a narrow foot, a round belly, and it opens like a flower.
      Lathe(32, Cream, 0, (.128, .034, Teal), (.132, .058, Teal.Light), (.112, .066, Cream), (.190, .108), (.252, .178), (.284, .262, Teal), (.292, .296, Cream), (.300, .346), (.314, .398, Gold), (.312, .410, Gold.Light), (.298, .410, Cream.Light), (.284, .350), (.268, .300)),
      Lathe(32, Terracotta, 0, (.287, .366, Terracotta.Shade), (.252, .370, Terracotta), (0, .370)));
    // Leaves on the band.
    for (var i = 0; i < 12; i++) {
      m.Add(Plate([(-.030, 0), (0, -.0125), (.030, 0), (0, .0125)], .008, i % 2 == 0 ? Cream : Mint, .002).Roll(24).Tip(13).Move(0, .280, .2885).Turn((i * 30) + 15));
    }
    m.Add(Tube(Curve(5, Around(82, .285, .318), Around(80, .385, .350), Around(79, .452, .268), Around(80, .388, .172), Around(84, .235, .150)), [.024, .025, .026, .027, .028, .028, .029, .030, .030, .030, .030, .029, .028, .028, .027, .026, .026, .026, .027, .028, .030], Cream, 9));
    // The bag has come up again, and its string hangs over the edge with a leaf on the label.
    m.Add(Hull(Clay, .009, Sand, (-.080, -.016, -.056), (.080, -.016, -.056), (-.080, -.016, .056), (.080, -.016, .056), (-.052, .022, -.036), (.052, .022, -.036), (-.066, .016, .046), (.030, .016, .046)).Turn(-34).Move(-.074, .374, .044));
    m.Add(Tube(Curve(4, (-.104, .386, .088), Around(-38, .235, .398), Around(-38, .308, .420), Around(-38, .322, .372), Around(-38, .300, .280)), [.0062], Snow, 5));
    var label = Mesh.Of(Plate([(-.062, -.150), (.062, -.150), (.062, -.028), (.030, 0), (-.030, 0), (-.062, -.028)], .012, Snow, .003), Plate([(0, -.128), (.030, -.092), (.022, -.056), (0, -.034), (-.022, -.056), (-.030, -.092)], .018, Leaf, .003), Block(.004, .084, .021, Moss.Light, 0).Lift(-.084));
    m.Add(label.Tip(-24).Move(0, .292, .320).Turn(-38));
    // One lump each.
    return m.Add(Box(.074, .066, .074, Snow, .010).Turn(24).Move(.205, .042, .300), Box(.070, .062, .070, Snow, .010).Turn(-14).Move(.112, .040, .352));
  }

  // Espresso ---------------------------------------------------------------------------------------------------------------

  private static Mesh Espresso() {
    var m = Mesh.Of(
      Lathe(30, Cream, 0, (.160, 0, Cream.Shade), (.172, .010, Cream), (.270, .022), (.372, .058, Crimson), (.384, .068, Crimson.Light), (.374, .074, Crimson), (.350, .066, Cream), (.240, .036), (0, .032)),
      Lathe(30, Crimson, 0, (.100, .032, Cream), (.104, .046, Crimson), (.140, .078), (.172, .130), (.186, .200), (.192, .272, Cream), (.190, .284, Cream.Light), (.170, .284, Cream), (.158, .200)),
      // Crema, darker in the middle.
      Lathe(30, Adobe, 0, (.167, .254, Mud), (.156, .258, Clay), (.142, .2585, Adobe), (0, .2595)));
    // Like on the back of a tiger.
    foreach (var (r, from, to) in ((double, double, double)[])[(.112, 10, 150), (.070, 80, 230), (.114, 196, 330), (.066, 262, 400), (.026, 20, 200)]) {
      m.Add(Tube([.. Enumerable.Range(0, 9).Select(i => Around(from + ((to - from) * i / 8), r - (.018 * Math.Sin(i * Math.PI / 8)), .2585))], [.001, .006, .009, .011, .011, .011, .009, .006, .001], Clay, 4).Map(p => p with { Y = .2585 + ((p.Y - .2585) * .30) }));
    }
    m.Add(Tube(Curve(4, Around(88, .178, .232), Around(86, .262, .246), Around(85, .292, .188), Around(87, .240, .128), Around(90, .160, .118)), [.019, .020, .020, .021, .021, .021, .022, .022, .022, .021, .021, .020, .020, .020, .020, .020, .020], Crimson, 8));
    // Spoon, on the edge of the saucer in front.
    var spoon = Mesh.Of(Ball(.050, Steel, 14, 8).Scale(1, .34, 1.46).Repaint((c, n, p) => n.Y > .5 && c.Length < .056 ? Steel.Light : p),
      Tube(Curve(4, (0, .004, .060), (0, .014, .120), (0, .024, .230), (0, .018, .350), (0, .016, .400)), [.012, .011, .0105, .010, .010, .010, .010, .0105, .011, .012, .013, .014, .016, .019, .021, .021, .014], Steel, 7).Scale(1, .7, 1));
    m.Add(spoon.Tip(-4).Turn(58).Move(-.040, .070, .262));
    // The cookie that comes with it.
    var cookie = Lathe(13, Sand, .010, (.092, 0, Adobe), (.104, .016, Sand), (.098, .034), (.060, .044), (0, .046)).Whittle(.004, 5);
    foreach (var (x, z, r) in ((double, double, double)[])[(-.045, .030, .016), (.030, .048, .014), (.052, -.018, .016), (-.012, -.052, .015), (.004, .004, .013), (-.066, -.026, .012)]) cookie.Add(Rock(r, r * .7, r, 10, (int)(x * 1000) + 90, Walnut, .002).Move(x, .044 - ((x * x) + (z * z)) * 1.5, z));
    return m.Add(cookie.Tip(14).Turn(-52).Move(-.232, .052, .118));
  }

  // Lemonade -----------------------------------------------------------------------------------------------------------------

  private static Mesh Lemonade() {
    const double LEVEL = .600;
    var m = Mesh.Of(
      Lathe(14, Birch, .006, (.205, 0, Birch), (.218, .030, Birch), (.232, .200, Mint), (.262, .460, Birch), (.276, .660), (.268, .672), (.246, .668), (.236, .560)).Smooth(false),
      Lathe(14, Gold, 0, (.243, LEVEL - .004, Mustard), (.224, LEVEL, Gold.Light), (0, LEVEL)));
    // A row of suns in the painted band.
    for (var i = 0; i < 7; i++) m.Add(Plate(Star(8, .042, .024), .010, Gold, .002).Tip(6.5).Move(0, .332, .2445).Turn((i + .5) * 360.0 / 7));
    // Ice, and a leaf of mint.
    foreach (var (x, z, turn, tip) in ((double, double, double, double)[])[(-.075, -.085, 22, 14), (.090, -.030, 58, -18), (.010, .105, 8, 10)]) m.Add(Block(.112, .100, .112, Paints.Ice, .016).Tip(tip).Turn(turn).Move(x, LEVEL + .014, z));
    foreach (var (x, z, turn) in ((double, double, double)[])[(-.128, .070, -64), (-.098, .118, -20)]) m.Add(Hull(Jungle, .003, (0, 0, -.052), (.030, .012, 0), (-.030, .012, 0), (0, .006, .058), (0, .020, 0)).Turn(turn).Move(x, LEVEL + .016, z));
    // Straw: striped like a sweet, and it has a knee.
    var straw = Curve(6, (.060, LEVEL - .020, .060), (-.030, LEVEL + .170, -.060), (-.110, LEVEL + .345, -.170), (-.085, LEVEL + .425, -.230), (.050, LEVEL + .470, -.250));
    m.Add(Tube(straw, [.0225], Cream, 10).Stencil(p => {
      var (at, off) = Along(straw, p);
      return Math.Cos((at * 8 * Math.Tau) + Math.Atan2(off.X, off.Z));
    }, _ => Crimson));
    // A slice of lemon on the edge.
    var slice = Lathe(26, Mustard, 0, (.148, -.019, Gold), (.156, -.012, Gold), (.156, .012, Gold), (.148, .019, Cream), (.130, .020, Cream), (0, .020));
    slice.Add(Lathe(26, Cream, 0, (0, -.020), (.130, -.020)));
    for (var i = 0; i < 8; i++) {
      foreach (var s in (int[])[-1, 1]) slice.Add(Slab([(.010, .026), (.045, .112), (.020, .123), (-.020, .123), (-.045, .112), (-.010, .026)], .005, Gold, .002, top: Gold.Light).Lift(.0195).Turn(i * 45).Scale(1, s, 1));
    }
    return m.Add(slice.Tip(90).Tip(-10).Turn(12).Move(.105, LEVEL + .150, .250));
  }

  // Stein ----------------------------------------------------------------------------------------------------------------------

  private static Mesh Stein() {
    const double TALL = .660;
    var m = new Mesh();
    // Staves, a little uneven, and two hoops that hold them.
    const int STAVES = 14, PARTS = 6;
    double At(double y) => .322 - (.034 * (y / TALL)) + (.012 * Math.Sin(y / TALL * Math.PI));
    for (var i = 0; i < STAVES; i++) {
      var paint = (i * 5 % 7) switch { 0 => Oak.Light, 3 => Oak.Shade, _ => Oak };
      // Seen from above: the outside, with its corners broken, and the inside.
      (double Side, double Less)[] cut = [(-.97, .010), (-.88, 0), (.88, 0), (.97, .010), (.97, .040), (-.97, .040)];
      V3[] Ring(int k) => [.. cut.Select(c => {
        var y = TALL * k / PARTS;
        var (sin, cos) = Math.SinCos(((i * 2) + c.Side) * Math.PI / STAVES);
        // Flat outside, like the wood that it is made of.
        var r = (At(y) - c.Less) / Math.Cos(c.Side * Math.PI / STAVES);
        return new V3(sin * r, y, cos * r);
      })];
      var stave = new Mesh();
      for (var k = 0; k < PARTS; k++) {
        var (low, high) = (Ring(k), Ring(k + 1));
        for (var c = 0; c < cut.Length; c++) {
          var d = (c + 1) % cut.Length;
          stave.Polys.Add(new Poly([low[c], low[d], high[d], high[c]], c is 0 or 2 ? paint.Edge : paint, smooth: true));
        }
      }
      var (floor, top) = (Ring(0), Ring(PARTS));
      stave.Polys.AddRange([new Poly([.. floor.Reverse()], paint.Shade), new Poly(top, paint.Light)]);
      m.Add(stave.Outward());
    }
    foreach (var (y, h) in ((double, double)[])[(.095, .052), (.500, .052)]) {
      m.Add(Lathe(28, Brass, .004, (At(y) + .006, y), (At(y) + .016, y + .006), (At(y + h) + .016, y + h - .006), (At(y + h) + .006, y + h)));
      for (var i = 0; i < 7; i++) m.Add(Dome(.0125, Gold, 7, 2, .7).Tip(90).Move(0, y + (h / 2), At(y) + .016).Turn((i * 360.0 / 7) + 12));
    }
    // A handle for a whole fist.
    var handle = Curve(5, (0, .548, .285), (0, .566, .410), (0, .520, .512), (0, .350, .546), (0, .190, .500), (0, .130, .395), (0, .140, .290));
    m.Add(Tube(handle, [.042, .044, .044, .042, .040, .040, .040, .040, .041, .042, .044, .046, .047, .047, .046, .044, .042, .040, .039, .038, .038, .038, .038, .038, .039, .040, .041, .042, .043, .043, .042], Walnut, 9).Turn(84));
    // Foam: one soft heap, and some of it has already got away.
    (V3 At, double R)[] heap = [
      ((0, TALL + .010, 0), .235), ((.140, TALL + .035, .080), .125), ((-.120, TALL + .045, .110), .135), ((-.130, TALL + .035, -.100), .130), ((.110, TALL + .040, -.120), .130), ((.020, TALL + .095, .010), .140), ((-.010, TALL + .010, .215), .100), ((.205, TALL + .008, -.030), .095), ((-.215, TALL + .008, .010), .095),
    ];
    double Foam(V3 p) {
      var d = double.MaxValue;
      foreach (var (at, r) in heap) d = d > 1e6 ? Egg(p, at, (r, r * .80, r)) : Melt(d, Egg(p, at, (r, r * .80, r)), .050);
      foreach (var (turn, length, r) in ((double, double, double)[])[(-24, .210, .050), (6, .110, .044), (-52, .080, .040)]) {
        V3 top = Around(turn, .285, TALL + .020), end = Around(turn, At(TALL - length) + .012, TALL - length);
        d = Melt(d, Sausage(p, top, end, r * .92, r), .040);
        d = Melt(d, Egg(p, Around(turn, .235, TALL + .030), (.085, .055, .085)), .050);
      }
      return d;
    }
    m.Add(Skin(Foam, (-.420, TALL - .300, -.420), (.420, TALL + .280, .420), .040, Snow).Stencil(p => TALL - .012 + (.016 * Math.Sin(p.X * 34)) - p.Y, _ => Snow.Shade with { Step = 1 }).Stencil(p => TALL - .050 + (.012 * Math.Sin((p.X * 30) + 1)) - p.Y, _ => Cream.Light));
    foreach (var (x, y, z, r) in ((double, double, double, double)[])[(.075, .190, .060, .022), (-.070, .180, .055, .017), (.010, .222, -.055, .019), (.150, .128, .040, .015), (-.020, .118, .190, .016)]) m.Add(Ball(r, Snow.Edge, 8, 5).Move(x, TALL + y, z));
    return m;
  }
}
