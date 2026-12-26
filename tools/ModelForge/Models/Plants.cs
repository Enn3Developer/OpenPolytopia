using ModelForge.Kit;
using static ModelForge.Kit.Paints;
using static ModelForge.Kit.Shapes;

namespace ModelForge.Models;

/// <summary>Something green for the table. Both can do without water until the match is over. They look towards +Z.</summary>
public static class Plants {
  public static IEnumerable<Model> All() {
    yield return new Model("table/cactus", Cactus()) { Reach = .16, Wash = .8 };
    yield return new Model("table/bonsai", Bonsai()) { Reach = .20, Wash = .85 };
  }

  // Cactus ---------------------------------------------------------------------------------------------------------------

  /// <summary>A stem in ribs, along a path, with a round end. The furrows are darker, and there are thorns on the ribs.</summary>
  private static Mesh Stem(V3[] path, double[] radii, int ribs, int seed) {
    const int FINE = 4;
    var (rings, crests) = (new List<V3[]>(), new List<(V3 At, V3 Out)[]>());
    var way = (path[1] - path[0]).Unit;
    var side = (Math.Abs(way.X) < .9 ? new V3(1, 0, 0) : new V3(0, 0, 1)).Cross(way).Unit;
    for (var i = 0; i < path.Length; i++) {
      way = i == 0 ? path[1] - path[0] : i == path.Length - 1 ? path[i] - path[i - 1] : (path[i + 1] - path[i]).Unit + (path[i] - path[i - 1]).Unit;
      way = way.Unit;
      side = (side - (way * side.Dot(way))).Unit;
      V3 across = way.Cross(side), at = path[i];
      var r = Math.Max(radii[i], .002);
      V3 Out(double a) => (side * Math.Cos(a)) + (across * Math.Sin(a));
      rings.Add([.. Enumerable.Range(0, ribs * FINE).Select(k => at + (Out(k * Math.Tau / (ribs * FINE)) * (r * (1 - (.17 * (1 - Math.Pow(Math.Abs(Math.Cos(k * Math.PI / FINE)), .7)))))))]);
      crests.Add([.. Enumerable.Range(0, ribs).Select(k => (at + (Out(k * Math.Tau / ribs) * r), Out(k * Math.Tau / ribs)))]);
    }
    var m = new Mesh();
    for (var i = 0; i + 1 < rings.Count; i++) {
      for (var k = 0; k < ribs * FINE; k++) {
        var j = (k + 1) % (ribs * FINE);
        m.Polys.Add(new Poly([rings[i][k], rings[i][j], rings[i + 1][j], rings[i + 1][k]], k % FINE is 1 or 2 ? Pine : Jungle.Light, smooth: true));
      }
    }
    m.Outward();
    var dice = new Dice(seed);
    for (var i = 1; i + 2 < path.Length; i += 2) {
      for (var k = 0; k < ribs; k++) {
        var (at, way2) = (V3.Lerp(crests[i][k].At, crests[i + 1][k].At, k % 2 == 0 ? .1 : .9), crests[i][k].Out);
        foreach (var s in (int[])[-1, 1]) m.Add(Cone(.0052, .046, Cream, 3).Aim((way2 + new V3(dice.Jitter(.3), s * .55, dice.Jitter(.3))).Unit).Move(at - (way2 * .004)));
      }
    }
    return m;
  }

  /// <summary>From bottom to top as thick as this, and then round.</summary>
  private static double[] Round(int points, double low, double middle, double top) => [.. Enumerable.Range(0, points).Select(i => {
    var t = (double)i / (points - 1);
    var r = t < .5 ? low + ((middle - low) * t * 2) : middle + ((top - middle) * ((t * 2) - 1));
    return t < .74 ? r : r * Math.Sqrt(Math.Max(0, 1 - Math.Pow((t - .74) / .26, 2)));
  })];

  private static Mesh Cactus() {
    var m = Mesh.Of(
      Lathe(20, Oak, .008, (.250, 0, Walnut), (.300, .018, Oak), (.308, .040), (.286, .036), (.240, .030)),
      Lathe(20, Tint, 0, (.186, .026, Tint.Shade), (.196, .036, Tint), (.246, .262, Tint.Shade), (.250, .268, Tint.Light), (.276, .274, Tint), (.282, .340, Tint.Light), (.274, .350), (.244, .350, Tint.Shade), (.236, .300)),
      Lathe(20, Mud, 0, (.240, .322, Mud.Shade), (.190, .330, Mud), (0, .342)));
    // A zigzag around the pot, and a dot in every corner of it.
    const int TEETH = 10;
    for (var i = 0; i < TEETH; i++) {
      foreach (var s in (int[])[-1, 1]) m.Add(Block(.0165, .126, .012, Cream, 0).Roll(s * -34).Tip(12.5).Move(0, .150, .2225).Turn((i + (s * .25)) * 360.0 / TEETH));
      m.Add(Dome(.0125, Gold, 6, 2, .7).Tip(90).Move(0, .156, .2225).Turn(i * 360.0 / TEETH), Dome(.0125, Gold, 6, 2, .7).Tip(90).Move(0, .142, .2195).Turn((i + .5) * 360.0 / TEETH));
    }
    foreach (var (x, z, r, seed) in ((double, double, double, int)[])[(.150, .110, .034, 3), (.185, .040, .024, 5), (-.120, .160, .029, 7), (-.180, .050, .022, 9), (.060, .185, .025, 11), (-.020, .200, .020, 13)]) m.Add(Rock(r, r * .8, r, 13, seed, seed % 4 == 1 ? Granite : Stone, .003).Move(x, .342, z));
    // The trunk and its arms: one has just had an idea.
    V3[] trunk = [.. Enumerable.Range(0, 15).Select(i => new V3(.012 * Math.Sin(i * .5), .300 + (i * .0520), -.010))];
    m.Add(Stem(trunk, Round(15, .128, .152, .140), 10, 4));
    m.Add(Stem(Curve(3, (-.080, .560, 0), (-.215, .560, .010), (-.292, .620, .015), (-.302, .730, .015), (-.298, .850, .015)), Round(13, .066, .082, .078), 7, 8));
    m.Add(Stem(Curve(3, (.080, .680, .010), (.200, .684, .020), (.268, .740, .025), (.276, .825, .025), (.274, .915, .025)), Round(13, .056, .070, .066), 7, 12));
    // It flowers once in a while, and only for whoever has waited.
    var flower = Mesh.Of(Lathe(10, Leaf, 0, (.030, -.030), (.046, .004), (.030, .014)), Ball(.030, Gold, 10, 6).Scale(1, .7, 1).Lift(.040));
    foreach (var (count, length, lean, paint, turn) in ((int, double, double, Paint, double)[])[(7, .150, 66, Magenta, 0), (7, .118, 38, Blossom, 25.7)]) {
      for (var i = 0; i < count; i++) {
        var petal = Hull(paint, .004, (-.012, 0, -.006), (.012, 0, -.006), (-.040, length * .56, -.002), (.040, length * .56, -.002), (0, length, -.008), (-.012, 0, .006), (.012, 0, .006), (-.034, length * .56, .010), (.034, length * .56, .010), (0, length * .96, .002));
        flower.Add(petal.Tip(lean).Move(0, .010, .016).Turn((i * 360.0 / count) + turn));
      }
    }
    for (var i = 0; i < 6; i++) flower.Add(Ball(.0085, Gold.Light, 6, 4).Move(0, .066, .020).Turn(i * 60));
    return m.Add(flower.Tip(24).Turn(-14).Move(-.004, 1.020, .036));
  }

  // Bonsai -----------------------------------------------------------------------------------------------------------------

  private static Mesh Bonsai() {
    // A low table, and the shallow pot on it.
    var m = Mesh.Of(Box(1.000, .034, .660, Walnut, .009).Lift(.050), Box(.900, .020, .560, Walnut.Shade, .004).Lift(.034));
    foreach (var x in (int[])[-1, 1]) foreach (var z in (int[])[-1, 1]) m.Add(Hull(Walnut, .006, (x * .400, .052, z * .230), (x * .470, .052, z * .230), (x * .400, .052, z * .300), (x * .470, .052, z * .300), (x * .430, 0, z * .255), (x * .478, 0, z * .255), (x * .430, 0, z * .306), (x * .478, 0, z * .306)));
    const double FLOOR = .084, RIM = .236;
    static (double, double)[] Oval(double w, double d) => [.. Enumerable.Range(0, 24).Select(i => {
      var (sin, cos) = Math.SinCos((i + .5) * Math.Tau / 24);
      return (Math.Sign(cos) * Math.Pow(Math.Abs(cos), .55) * w, Math.Sign(sin) * Math.Pow(Math.Abs(sin), .55) * d);
    })];
    static V3[] Level(double w, double d, double y) => [.. Oval(w, d).Select(p => new V3(p.Item1, y, p.Item2))];
    Mesh Wall(Paint paint, params (double W, double D, double Y)[] rings) => Loft([.. rings.Select(r => Level(r.W, r.D, r.Y))], paint, smooth: true);
    m.Add(Wall(Deep, (.330, .200, FLOOR + .012), (.350, .216, FLOOR + .020), (.392, .250, RIM - .040)), Wall(Deep.Light, (.392, .250, RIM - .041), (.424, .280, RIM - .034), (.428, .284, RIM - .006), (.420, .276, RIM)));
    foreach (var (x, z) in ((int, int)[])[(-1, -1), (1, -1), (-1, 1), (1, 1)]) m.Add(Box(.080, .022, .060, Deep.Shade, .005).Move(x * .240, FLOOR - .001, z * .140));
    // Moss in hills, a path of sand and a rock that is a mountain to somebody.
    m.Add(Slab(Oval(.396, .252), .012, Moss.Shade, .004).Lift(RIM - .006));
    foreach (var (x, z, rx, rz, h, seed) in ((double, double, double, double, double, int)[])[(-.165, -.030, .200, .175, .062, 3), (.100, -.100, .210, .120, .046, 5), (.275, .020, .110, .150, .034, 7), (-.300, .080, .080, .110, .030, 9), (-.050, .150, .130, .070, .030, 11)]) m.Add(Rock(rx, h, rz, 26, seed, seed % 4 == 1 ? Leaf : Moss, .004, .10, 0).Soften().Move(x, RIM - .004, z));
    // It goes through a gate, and up to the tree.
    V3[] path = Curve(5, (.072, 0, .222), (.118, 0, .178), (.112, 0, .130), (.128, 0, .075), (.118, 0, .020), (.060, 0, -.020));
    (double, double) Edge(int i, double s) {
      var way = (path[Math.Min(i + 1, path.Length - 1)] - path[Math.Max(i - 1, 0)]).Unit;
      var wide = s * (.034 - (.010 * i / path.Length));
      return (path[i].X + (way.Z * wide), path[i].Z - (way.X * wide));
    }
    m.Add(Slab([.. Enumerable.Range(0, path.Length).Select(i => Edge(i, 1)), .. Enumerable.Range(0, path.Length).Reverse().Select(i => Edge(i, -1))], .017, Sand, .004).Lift(RIM - .006));
    var gate = Mesh.Of(Block(.150, .015, .020, Crimson, .003).Lift(.118), Hull(Crimson.Shade, .002, (-.092, .140, -.014), (.092, .140, -.014), (-.092, .140, .014), (.092, .140, .014), (-.080, .128, -.011), (.080, .128, -.011), (-.080, .128, .011), (.080, .128, .011)), Block(.012, .018, .014, Crimson, 0).Lift(.106));
    foreach (var s in (int[])[-1, 1]) gate.Add(Lathe(7, Crimson, 0, (.0125, 0, Ink), (.0120, .016, Crimson), (.0095, .130)).Roll(s * 3).Move(s * .056, 0, 0));
    m.Add(gate.Add(Block(.104, .010, .012, Crimson, 0).Lift(.092)).Turn(-6).Move(.122, RIM + .008, .098));
    m.Add(Rock(.068, .086, .056, 18, 21, Slate, .006, .14, 0).Turn(20).Move(.295, RIM + .010, .090), Rock(.036, .036, .034, 13, 23, Stone, .004, .12, 0).Move(.225, RIM + .008, .165));
    // The trunk has been told for fifty years where to go. It has roots like fingers.
    V3[] trunk = Curve(4, (-.165, RIM + .010, -.030), (-.150, .380, -.035), (-.040, .480, -.045), (.060, .570, -.040), (.050, .680, -.050), (-.045, .770, -.050), (-.080, .880, -.045), (-.030, .970, -.040));
    m.Add(Tube(trunk, [.. trunk.Select((_, i) => .088 - (.062 * Math.Pow((double)i / (trunk.Length - 1), .8)))], Mud, 8, smooth: false).Whittle(.004, 4));
    foreach (var (turn, length, r) in ((double, double, double)[])[(20, .170, .038), (85, .150, .034), (150, .120, .032), (215, .135, .034), (290, .160, .036), (335, .150, .030)]) {
      m.Add(Tube(Curve(3, (0, .105, .040), (0, .058, .088), (0, .020, length)), [.036, .034, .032, .029, .025, .018, .008], Mud.Shade, 6, smooth: false).Scale(r / .036, 1, 1).Turn(turn).Move(-.165, RIM + .006, -.030));
    }
    // Branches, and what grows at the end of them: flat clouds, one above the other.
    foreach (var (from, bend, to, r) in ((int, V3, V3, double)[])[(9, (.180, .610, -.020), (.300, .640, .010), .030), (15, (.150, .720, -.080), (.200, .800, -.070), .022), (19, (-.190, .740, -.010), (-.300, .735, .020), .030)]) {
      m.Add(Tube([trunk[from], bend, to], [r, r * .8, r * .5], Mud, 6, smooth: false));
    }
    foreach (var (at, w, h, d, seed) in ((V3, double, double, double, int)[])[
      ((.330, .665, .010), .200, .078, .165, 31), ((-.335, .765, .020), .215, .082, .175, 41), ((.190, .845, -.080), .150, .066, .130, 51), ((-.030, 1.020, -.040), .205, .096, .170, 61)]) {
      var dice = new Dice(seed);
      var cloud = Rock(w * .80, h * 1.12, d * .82, 24, seed, Jungle, .007, .08, -h * .42);
      for (var i = 0; i < 6; i++) {
        var a = (i * 60) + dice.Jitter(14);
        var k = dice.Range(.40, .54);
        cloud.Add(Rock(w * k, h * dice.Range(.62, .84), d * k, 15, seed + i + 1, i % 2 == 0 ? Jungle : Pine, .006, .09, -h * .30).Move(Math.Sin(a * Math.PI / 180) * w * .60, -h * .10, Math.Cos(a * Math.PI / 180) * d * .60));
      }
      // The light comes from above, also when it's painted on.
      m.Add(cloud.Soften().Repaint((c, n, p) => p.Step == 2 ? p : n.Y > .80 && c.Y > h * .30 ? Leaf : n.Y < -.10 ? Pine.Shade : p).Move(at));
    }
    return m;
  }
}
