using ModelForge.Kit;
using static ModelForge.Kit.Paints;
using static ModelForge.Kit.Shapes;
using static ModelForge.Models.Parts;

namespace ModelForge.Models;

public static partial class Units {
  /// <summary>
  /// The people of the sea. Whoever walks and swims has a stand and a fish tail; the animals that never leave the
  /// water float like ships, with the waterline at y = 0.
  /// </summary>
  private static IEnumerable<Model> Aquarion() {
    yield return Unit("mermaid", Mermaid(), (0, .390, 0));
    yield return Unit("mermaid_archer", MermaidArcher(), (0, .390, 0));
    yield return Unit("mermaid_defender", MermaidDefender(), (0, .390, 0));
    yield return Unit("swordsmaid", Swordsmaid(), (0, .400, 0));
    yield return Unit("scuba", Scuba());
    yield return Unit("mermaid_dagger", MermaidDagger());
    yield return Unit("siren", Siren(), (0, .398, 0));
    yield return Unit("shark", Shark());
    yield return Unit("jelly", Jelly());
    yield return Unit("puffer", Puffer());
  }

  /// <summary>Radii along a swept part, evenly spread between a few key values.</summary>
  internal static double[] Taper(int points, params double[] keys) => [.. Enumerable.Range(0, points).Select(i => {
    var t = (double)i / (points - 1) * (keys.Length - 1);
    var k = Math.Min((int)t, keys.Length - 2);
    return keys[k] + ((keys[k + 1] - keys[k]) * (t - k));
  })];

  /// <summary>Sweeps a round section along a path and covers it with rows of scales, in turn of one paint and the other.</summary>
  private static Mesh Scales(V3[] path, double[] radii, Paint one, Paint other, int sides = 11) {
    var tube = Tube(path, radii, one, sides);
    var rings = new List<V3[]>();
    for (var r = 0; r < path.Length; r++) {
      // Every other ring is turned by half a facet: the triangles in between pair up into diamonds.
      var from = r < path.Length - 1 ? r : r - 1;
      V3 At(int i) => tube.Polys[(from * sides) + (((i % sides) + sides) % sides)].V[r == from ? 0 : 3];
      var center = path[r];
      rings.Add([.. Enumerable.Range(0, sides).Select(i => r % 2 == 0 ? At(i) : center + (((At(i) + At(i + 1)) / 2) - center).Unit * (At(i) - center).Length)]);
    }
    var m = new Mesh();
    for (var r = 0; r + 1 < rings.Count; r++) {
      var (low, high, paint, next) = (rings[r], rings[r + 1], r % 2 == 0 ? one : other, r % 2 == 0 ? other : one);
      for (var i = 0; i < sides; i++) {
        var j = (i + 1) % sides;
        if (r % 2 == 0) {
          m.Polys.Add(new Poly([low[i], low[j], high[i]], paint, true));
          m.Polys.Add(new Poly([low[j], high[j], high[i]], next, true));
        }
        else {
          m.Polys.Add(new Poly([low[i], high[j], high[i]], next, true));
          m.Polys.Add(new Poly([low[i], low[j], high[j]], paint, true));
        }
      }
    }
    foreach (var (ring, last) in ((V3[], bool)[])[(rings[0], false), (rings[^1], true)]) {
      var center = ring.Aggregate(V3.Zero, (sum, p) => sum + p) / sides;
      for (var i = 0; i < sides; i++) m.Polys.Add(new Poly(last ? [ring[i], ring[(i + 1) % sides], center] : [ring[(i + 1) % sides], ring[i], center], one, true));
    }
    return m.Outward();
  }

  /// <summary>Forked tail fin pointing up, with its root at the origin.</summary>
  internal static Mesh Fluke(double size, Paint fin) => Mesh.Of(
    Plate([(0, 0), (.026, .030), (.088, .070), (.128, .150), (.060, .128), (0, .088), (-.060, .128), (-.128, .150), (-.088, .070), (-.026, .030)], .018, fin, .006),
    Block(.012, .075, .026, fin.Shade, .003).Move(0, .044, 0),
    Block(.010, .080, .024, fin.Shade, .003).Roll(-46).Move(.052, .070, 0), Block(.010, .080, .024, fin.Shade, .003).Roll(46).Move(-.052, .070, 0)).Scale(size);

  /// <summary>Tail of a mermaid: it leaves the waist, coils on the stand and lifts its fin on the right hand side.</summary>
  internal static Mesh FishTail(Paint one, Paint other, Paint fin) {
    var path = Curve(3, (0, .245, -.004), (0, .160, .002), (.014, .094, .034), (-.040, .076, .108), (-.128, .078, .086), (-.172, .096, .000), (-.186, .150, -.048));
    var coil = Scales(path, Taper(path.Length, .090, .108, .104, .082, .064, .044, .024), one, other);
    // It lies on the stand, and doesn't come out of it below.
    coil.Map(p => p.Y < .02 ? p with { Y = .02 } : p);
    return coil.Add(Fluke(1.0, fin).Tip(-10).Roll(18).Turn(14).Move(-.186, .140, -.050));
  }

  /// <summary>Upper half of a mermaid, from the belt of shells to the neck at y = .392.</summary>
  private static Mesh Bust(Paint cloth, double wide = 1) => Mesh.Of(
    Lathe(14, cloth, .007, (.094 * wide, .208, Gold), (.100 * wide, .232, cloth), (.114 * wide, .304), (.084 * wide, .366), (.050, .394)),
    Torus(.070, .013, Gold, 14, 5).Lift(.380));

  /// <summary>Arm of the people of the sea: the hand has the color of their skin.</summary>
  private static Mesh TideArm(V3 shoulder, V3 hand, Paint sleeve, double r = .036) => Arm(shoulder, hand, sleeve, r).Repaint((_, _, p) => p.Ramp == sleeve.Ramp ? p : SkinTide with { Step = p.Step });

  /// <summary>Ribbed scallop shell facing +Z, its hinge at the bottom and the origin in the middle.</summary>
  internal static Mesh Scallop(double r, Paint one, Paint other, int ribs = 7, double spread = 156, double bulge = .34) {
    var m = new Mesh();
    V3 At(double degrees, double t, double lift) {
      var (sin, cos) = Math.SinCos(degrees * Math.PI / 180);
      var dome = bulge * r * Math.Sin(Math.PI * (.10 + (t * .62))) * (1 - (Math.Pow(degrees / spread, 2) * 1.5));
      return new V3(sin * t * r * 1.34, (-r * .86) + (((cos * .86) + .14) * t * r * 1.80), dome + lift);
    }
    for (var i = 0; i < ribs; i++) {
      double from = (-spread / 2) + (spread * i / ribs), to = from + (spread / ribs), mid = (from + to) / 2;
      var paint = i % 2 == 0 ? one : other;
      foreach (var (near, far) in ((double, double)[])[(.14, .62), (.60, 1)]) {
        var rim = far >= 1 ? .955 : far;
        m.Add(Hull(paint, r * .030,
          At(from, near, -.020), At(to, near, -.020), At(from, rim, -.020), At(to, rim, -.020), At(mid, far, -.020),
          At(from, near, 0), At(to, near, 0), At(from, rim, 0), At(to, rim, 0),
          At(mid, near, r * .10), At(mid, far, r * .10)));
      }
    }
    return m.Add(Hull(Gold, .006, (-r * .34, -r * .84, .000), (r * .34, -r * .84, .000), (-r * .30, -r * .60, .012), (r * .30, -r * .60, .012), (-r * .30, -r * .84, r * .20), (r * .30, -r * .84, r * .20), (-r * .22, -r * .62, r * .22), (r * .22, -r * .62, r * .22)));
  }

  /// <summary>Spiral horn of a narwhal used as a blade. Origin in the grip, pointing up.</summary>
  private static Mesh Horn(double length, double r = .024) {
    var rings = new List<Ring>();
    const int TURNS = 6;
    for (var i = 0; i < TURNS; i++) {
      double low = (double)i / TURNS, high = (i + .72) / TURNS;
      rings.Add(new Ring(r * (1 - (low * .92)), .035 + (length * low), Cream));
      rings.Add(new Ring(r * (1 - (high * .90)) * .86, .035 + (length * high), Birch));
    }
    rings.Add(new Ring(0, .035 + length));
    return Mesh.Of(Lathe(8, Cream, 0, [.. rings]), Lathe(10, Coral, .006, (.030, .018), (.048, .030), (.034, .044)), Peg(.0135, .062, Teal, 0, 7).Lift(-.034), Ball(.018, Gold, 8, 5).Lift(-.040));
  }

  private static Mesh Mermaid() => Mesh.Of(
    Stand(), FishTail(Teal, SkinTide, Tint), Bust(Tint),
    TideArm((-.104, .334, 0), (-.196, .258, .084), SkinTide, .033), TideArm((.104, .334, 0), (.170, .236, .112), SkinTide, .033),
    Plate(Star(5, .030, .014), .016, Coral, .004).Tip(-8).Move(0, .292, .118),
    Horn(.300).Tip(-2).Roll(15).Move(-.200, .260, .090),
    Scallop(.112, Tint, Cream, 5).Turn(20).Tip(-4).Move(.178, .240, .127));

  private static Mesh MermaidArcher() {
    var m = Mesh.Of(Stand(), FishTail(Teal, SkinTide, Tint), Bust(Tint, .96),
      TideArm((-.100, .334, 0), (-.158, .252, .110), SkinTide, .031), TideArm((.100, .334, 0), (.200, .290, .120), SkinTide, .031),
      Bow(.50, Gold, GlowSpirit).Scale(1.08).Turn(70).Move(.184, .334, .110),
      Arrow(GlowSpirit).Tip(18).Roll(64).Move(-.120, .216, .112));
    // Coral knobs at the tips of the bow.
    foreach (var y in (double[])[.268, -.268]) m.Add(Ball(.024, Coral, 8, 5).Move(new V3(0, y, -.047).Rotate((0, 1, 0), 70) + new V3(.184, .334, .110)));
    // The quiver is a whelk full of arrows.
    m.Add(Mesh.Of(Lathe(9, Blossom, .005, (.004, -.070, Rose), (.030, -.010, Blossom), (.052, .070, Rose), (.058, .110, Blossom), (.048, .150, Cream), (.036, .150, Rose)).Whittle(.002, 3), Quiver(Tint).Lift(.030).Scale(.92)).Roll(-24).Tip(-12).Move(.010, .205, -.130));
    return m;
  }

  private static Mesh MermaidDefender() => Mesh.Of(
    Stand(), FishTail(Deep, Sea, Tint), Bust(Tint, 1.08),
    Dome(.058, Gold, 10, 3).Roll(62).Move(-.100, .322, 0), Dome(.058, Gold, 10, 3).Roll(-62).Move(.100, .322, 0),
    TideArm((-.112, .322, 0), (-.206, .262, .066), SkinTide, .036), TideArm((.112, .322, 0), (.120, .240, .172), SkinTide, .036),
    Harpoon(.70, .255).Tip(-2).Roll(5).Move(-.210, .262, .070),
    // At arm's length: some of them have a beard.
    Scallop(.205, Tint, Cream).Turn(12).Tip(-7).Move(.068, .262, .177));

  /// <summary>Spear with a barbed head. Origin in the grip, pointing up.</summary>
  private static Mesh Harpoon(double length, double grip) => Mesh.Of(
    Peg(.0125, length, Teal, 0, 7).Lift(-grip),
    Plate([(-.012, 0), (.012, 0), (.014, .040), (.046, .014), (.036, .074), (0, .140), (-.036, .074), (-.046, .014), (-.014, .040)], .020, Gold, .007).Lift(length - grip - .010),
    Torus(.016, .007, Coral, 8, 5).Lift(length - grip - .040), Torus(.016, .007, Coral, 8, 5).Lift(length - grip - .062));

  private static Mesh Swordsmaid() {
    var m = Mesh.Of(Stand(), FishTail(Deep, Sea, Tint),
      // Cuirass of scales with a painted front.
      Lathe(14, Steel, .007, (.100, .208, Gold), (.106, .234, Steel), (.122, .306), (.090, .370), (.052, .400)).Front(Tint, 45, .23, .36),
      Torus(.074, .014, Gold, 14, 5).Lift(.386), Plate(Star(5, .036, .016), .016, Gold, .004).Tip(-8).Move(0, .292, .124));
    foreach (var s in (int[])[-1, 1]) {
      // Shoulder plates growing into fins.
      m.Add(Dome(.064, Gold, 12, 3, .92).Roll(s * -54).Move(s * .104, .326, 0));
      foreach (var (a, l) in ((double, double)[])[(26, .115), (52, .135), (80, .112)]) m.Add(Plate([(-.018, 0), (.018, 0), (.026, l * .62), (0, l), (-.022, l * .55)], a > 30 && a < 70 ? .017 : .014, a > 30 && a < 70 ? Tint : Tint.Light, .004).Roll(s * -a).Tip(-16).Move(s * .112, .336, -.018));
      m.Add(TideArm((s * .114, .322, .01), s < 0 ? (-.196, .292, .100) : new V3(.176, .226, .118), Steel, .035));
    }
    // One long wavy blade held high, a short one kept low.
    m.Add(WaveBlade(.44).Tip(-5).Roll(16).Move(-.200, .292, .106), WaveBlade(.25).Tip(6).Roll(-30).Move(.182, .228, .124));
    return m;
  }

  /// <summary>Blade with the profile of a wave. Origin in the grip, pointing up.</summary>
  private static Mesh WaveBlade(double length) {
    var edge = new List<(double, double)>();
    for (var i = 0; i <= 6; i++) edge.Add((.030 + (i % 2 == 0 ? 0 : .013) - (i * .0012), .035 + (length * .84 * i / 6)));
    var back = new List<(double, double)>();
    for (var i = 6; i >= 0; i--) back.Add((-.028 + (i % 2 == 0 ? .008 : 0) + (i * .0012), .035 + (length * .84 * i / 6)));
    return Mesh.Of(Plate([.. edge, (0, .035 + length), .. back], .024, Steel, .008),
      Hull(Gold, .006, (-.060, .036, -.018), (.060, .036, -.018), (-.060, .036, .018), (.060, .036, .018), (-.078, .062, 0), (.078, .062, 0), (0, .014, .018), (0, .014, -.018)),
      Peg(.0135, .062, Teal, 0, 7).Lift(-.036), Ball(.019, Coral, 8, 5).Lift(-.044));
  }

  /// <summary>Somebody from the lagoon who has had enough: a hood over the gills, and a spine of an urchin in each fist.</summary>
  private static Mesh MermaidDagger() {
    var m = Mesh.Of(Stand(), FishTail(Navy, Deep, Tint), Bust(Ink, .94),
      Ball(.124, SkinTide, 16, 10).Move(0, .492, 0),
      Lathe(14, Tint, .006, (.030, -.012), (.108, .012), (.132, .070), (.128, .098)).Tip(-6).Move(0, .388, .004),
      Lathe(14, Tint, .006, (.129, .0), (.133, .028), (.107, .084), (.049, .116), (0, .124)).Tip(-20).Move(0, .522, -.016));
    foreach (var s in (int[])[-1, 1]) {
      m.Add(Ball(.018, Ink, 9, 6).Scale(1, 1.45, .45).Tip(-10).Turn(s * 21).Move(s * .043, .512, .114));
      m.Add(Block(.050, .015, .018, Teal.Shade, .004).Roll(s * -16).Tip(-14).Move(s * .043, .546, .108));
      // The hood has fins of its own.
      m.Add(Plate([(0, -.040), (.052, -.066), (.104, -.030), (.074, -.006), (.128, .036), (.080, .042), (.092, .096), (.036, .070), (0, .050)], .016, Tint.Light, .005).Scale(s, 1, 1).Turn(s * 16).Move(s * .118, .512, -.010));
      m.Add(TideArm((s * .096, .326, 0), (s * .196, .262, .096), Ink, .031));
      m.Add(Dagger(Coral).Scale(1.34).Tip(16).Roll(s * -26).Move(s * .200, .262, .108));
    }
    return m;
  }

  private static Mesh Scuba() {
    var m = Mesh.Of(Stand(),
      Lathe(14, Navy, .007, (.112, .060, Navy), (.120, .096), (.102, .176, Tint), (.108, .238, Navy), (.112, .300), (.086, .356), (.070, .372)),
      Lathe(8, Brass, .004, (.026, 0), (.022, .016)).Tip(90).Move(0, .208, .100),
      // Bolted collar and copper helmet.
      Lathe(14, Brass, .008, (.122, .330, Brass), (.128, .352), (.086, .384)), Ball(.146, Brass, 16, 10).Move(0, .496, 0), Torus(.144, .008, Gold, 16, 4).Lift(.500),
      Lathe(10, Gold, .005, (.040, 0), (.034, .022), (.014, .030)).Move(0, .634, 0));
    for (var i = 0; i < 6; i++) m.Add(Ball(.011, Gold, 6, 4).Move(Math.Sin((i + .5) * Math.Tau / 6) * .118, .356, Math.Cos((i + .5) * Math.Tau / 6) * .118));
    // Portholes: a big one in front, with two eyes behind the glass.
    m.Add(Lathe(16, Gold, .007, (.098, 0), (.094, .026), (.074, .026), (.072, .016)).Tip(78).Move(0, .506, .112), Lathe(16, Navy.Shade, 0, (.076, 0), (.066, .012), (0, .022)).Tip(78).Move(0, .509, .134));
    foreach (var s in (int[])[-1, 1]) {
      m.Add(Ball(.016, GlowSpirit, 8, 5).Scale(1, 1.5, .5).Tip(-12).Move(s * .030, .514, .158));
      m.Add(Lathe(12, Gold, .005, (.048, 0), (.046, .018), (.034, .018), (.032, .010)).Tip(90).Turn(s * 90).Move(s * .134, .500, .010), Lathe(12, Navy.Shade, 0, (.034, 0), (.028, .006), (0, .009)).Tip(90).Turn(s * 90).Move(s * .146, .500, .010));
      // Air tanks and flippers.
      m.Add(Lathe(10, Tint, .007, (.040, .170, Tint), (.044, .190), (.044, .330, Cream), (.044, .350, Tint), (.024, .376, Brass), (.012, .392)).Move(s * .050, 0, -.128));
      m.Add(Hull(Tint, .008, (s * .030, .044, .010), (s * .088, .044, .010), (s * .020, .044, .150), (s * .150, .044, .165), (s * .080, .044, .205), (s * .040, .076, .020), (s * .080, .076, .020)));
      m.Add(Arm((s * .098, .316, 0), s < 0 ? (-.186, .250, .110) : new V3(.180, .226, .118), Navy.Light, .034));
      m.Add(Tube(Curve(3, (s * .050, .386, -.128), (s * .120, .430, -.150), (s * .158, .470, -.070), (s * .104, .440, .030)), [.0115], Ink, 5));
    }
    m.Add(Dagger(GlowSpirit).Tip(26).Roll(10).Move(-.188, .250, .114));
    // Harpoon gun.
    m.Add(Mesh.Of(Block(.036, .044, .150, Walnut, .008), Tube((0, .020, -.050), (0, .020, .190), .011, Iron, 7), Cone(.024, .060, Gold, 6).Tip(90).Move(0, .020, .185), Block(.110, .014, .018, Coral, .004).Move(0, .020, .070)).Turn(-62).Roll(8).Move(.172, .244, .136));
    // Bubbles.
    foreach (var (x, y, z, r) in ((double, double, double, double)[])[(.070, .690, -.030, .017), (.040, .742, -.020, .012), (.092, .764, -.040, .008)]) m.Add(Ball(r, Paints.Ice.Edge, 8, 5).Move(x, y, z));
    return m;
  }

  /// <summary>A pair of quavers cut from one piece, facing +Z. Origin in the middle.</summary>
  private static Mesh Quaver(double size, Paint paint) => Mesh.Of(
    Plate([(-.052, -.060), (-.036, -.060), (-.036, .040), (.040, .058), (.040, -.044), (.056, -.044), (.056, .092), (-.052, .068)], .022, paint, .004),
    Ball(.027, paint, 9, 6).Scale(1.25, .85, .6).Roll(18).Move(-.062, -.064, 0), Ball(.027, paint, 9, 6).Scale(1.25, .85, .6).Roll(18).Move(.030, -.048, 0)).Scale(size);

  private static Mesh Siren() {
    var m = Mesh.Of(Stand(), FishTail(Violet, Lilac, Tint),
      Lathe(14, Tint, .007, (.098, .206, GlowPearl), (.104, .230, Tint), (.110, .300), (.084, .366), (.05, .396)).Front(Cream, 24, .22, .37), Torus(.071, .013, GlowPearl, 14, 5).Lift(.382));
    foreach (var s in (int[])[-1, 1]) {
      // Sleeves that open like sea anemones.
      V3 shoulder = (s * .098, .336, 0), hand = s < 0 ? (-.184, .320, .110) : new V3(.176, .280, .112);
      m.Add(Tube([shoulder, V3.Lerp(shoulder, hand, .45) + new V3(0, .004, 0), V3.Lerp(shoulder, hand, .90)], [.034, .040, .060], Tint.Shade, 9), Ball(.034, SkinTide, 9, 6).Move(hand));
    }
    // Lyre carved from two coral branches.
    var lyre = Mesh.Of(
      Tube(Curve(4, (0, -.120, 0), (.090, -.088, 0), (.092, .020, 0), (.060, .100, 0), (.104, .176, 0)), [.022, .021, .020, .020, .019, .019, .018, .018, .017, .017, .016, .016, .015, .014, .012, .010, .008], Coral, 7),
      Tube(Curve(4, (0, -.120, 0), (-.090, -.088, 0), (-.092, .020, 0), (-.060, .100, 0), (-.104, .176, 0)), [.022, .021, .020, .020, .019, .019, .018, .018, .017, .017, .016, .016, .015, .014, .012, .010, .008], Coral, 7),
      Peg(.010, .170, Gold, .003, 7).Lift(-.085).Roll(90).Move(0, .112, 0), Ball(.020, Gold, 8, 5).Move(0, -.128, 0));
    foreach (var x in (double[])[-.036, -.012, .012, .036]) lyre.Add(Tube((x * .8, -.110, 0), (x, .112, 0), .0036, GlowSpirit, 4));
    m.Add(lyre.Tip(-8).Turn(16).Roll(-8).Move(.178, .328, .140));
    // The song itself.
    m.Add(Quaver(1.05, GlowSpirit).Turn(10).Roll(-8).Move(-.232, .540, .118), Quaver(.66, GlowMagic).Turn(-14).Roll(12).Move(-.150, .455, .165), Ball(.013, GlowSpirit, 7, 5).Move(-.262, .420, .120));
    return m;
  }

  private static Mesh Shark() {
    var m = Mesh.Of(
      // Back, then the head that ends in the upper jaw.
      Hull(Slate, .020, (-.100, .070, .150), (.100, .070, .150), (-.062, .196, .130), (.062, .196, .130), (-.124, .040, .030), (.124, .040, .030), (-.076, .214, .000), (.076, .214, .000),
        (-.110, -.020, .040), (.110, -.020, .040), (-.086, .020, -.150), (.086, .020, -.150), (-.046, .172, -.150), (.046, .172, -.150), (-.028, .050, -.290), (.028, .050, -.290), (0, .118, -.300)),
      Hull(Slate, .018, (-.104, .082, .130), (.104, .082, .130), (-.066, .192, .120), (.066, .192, .120), (-.092, .096, .235), (.092, .096, .235), (-.052, .176, .235), (.052, .176, .235), (-.046, .116, .345), (.046, .116, .345), (0, .150, .360), (0, .112, .375)),
      // White belly and lower jaw, dropped open.
      Hull(Snow, .012, (-.094, .052, .140), (.094, .052, .140), (-.108, .030, .030), (.108, .030, .030), (-.088, -.050, .110), (.088, -.050, .110), (-.082, -.050, -.080), (.082, -.050, -.080), (-.076, .030, -.140), (.076, .030, -.140)),
      Hull(Snow, .010, (-.090, .030, .130), (.090, .030, .130), (-.078, -.045, .130), (.078, -.045, .130), (-.058, .000, .285), (.058, .000, .285), (-.044, -.040, .265), (.044, -.040, .265), (0, -.004, .306)),
      Hull(Crimson, .004, (-.080, .088, .150), (.080, .088, .150), (-.076, .030, .150), (.076, .030, .150), (-.052, .096, .290), (.052, .096, .290), (-.050, .006, .262), (.050, .006, .262)),
      // Dorsal fin and tail painted by the owner.
      Plate([(-.110, 0), (.080, 0), (.030, .100), (-.058, .218), (-.080, .206), (-.066, .090)], .034, Tint, .010).Turn(-90).Move(0, .192, -.050),
      Tube(Curve(3, (0, .092, -.270), (0, .088, -.345), (.022, .100, -.400)), Taper(7, .040, .026, .018), Slate, 8),
      Plate([(0, -.020), (.034, .020), (.096, .150), (.066, .162), (-.010, .066), (-.070, -.070), (-.044, -.078)], .028, Tint, .009).Turn(-84).Move(.020, .108, -.385),
      // Harness.
      Tube(Curve(3, (-.128, -.010, .062), (-.112, .120, .056), (0, .226, .050), (.112, .120, .056), (.128, -.010, .062)), [.016], Tint, 7), Ball(.024, Gold, 9, 6).Move(0, .236, .052));
    foreach (var s in (int[])[-1, 1]) {
      m.Add(Plate([(0, .030), (.110, -.020), (.196, -.100), (.176, -.116), (.090, -.090), (.000, -.070)], .024, Slate.Shade, .007).Scale(s, 1, 1).Tip(74).Turn(s * 8).Move(s * .104, .030, .040));
      m.Add(Ball(.030, Snow, 11, 7).Scale(.6, 1, 1).Move(s * .074, .142, .206), Ball(.020, Ink, 9, 6).Scale(.6, 1.1, 1).Move(s * .083, .142, .216), Ball(.007, Snow.Edge, 5, 4).Move(s * .094, .150, .222));
      m.Add(Hull(Slate.Shade, .004, (s * .050, .180, .160), (s * .078, .172, .160), (s * .046, .188, .165), (s * .074, .186, .170), (s * .052, .158, .246), (s * .092, .144, .240), (s * .050, .172, .244), (s * .090, .160, .238)));
      for (var i = 0; i < 3; i++) m.Add(Block(.008, .056, .011, Slate.Shade, .001).Roll(s * 14).Tip(16).Move(s * (.105 + (i * .004)), .092, .096 - (i * .030)));
      // Teeth around the open mouth, pointing at each other.
      foreach (var (x, z) in ((double, double)[])[(.012, .347), (.036, .338), (.056, .306), (.070, .272), (.082, .236)]) m.Add(Cone(.013, .036, Snow, 4).Tip(180).Move(s * x, .116 - (z < .30 ? .014 : 0), z - .008));
      foreach (var (x, z) in ((double, double)[])[(.014, .290), (.040, .272), (.060, .236), (.070, .200)]) m.Add(Cone(.012, .032, Snow, 4).Move(s * x, z > .25 ? -.004 : .006, z));
    }
    return m;
  }

  private static Mesh Jelly() {
    var m = Mesh.Of(
      // Bell with a scalloped hem.
      Lathe(16, Tint, .008, (.150, .185, Tint.Shade), (.212, .200, Tint), (.226, .240), (.206, .320), (.150, .392), (.070, .428), (0, .434)),
      Lathe(16, Blossom, 0, (.060, .150), (.150, .188), (.196, .206)));
    for (var i = 0; i < 12; i++) m.Add(Ball(.042, i % 2 == 0 ? Tint : Tint.Light, 8, 5).Scale(1, .72, .62).Move(0, .200, .206).Turn(i * 30));
    foreach (var (a, e, r) in ((double, double, double)[])[(100, 40, .030), (-105, 34, .034), (150, 52, .028), (-150, 56, .024), (60, 62, .024), (-55, 66, .028), (0, 88, .026)]) {
      var (sa, ca) = Math.SinCos(a * Math.PI / 180);
      var (se, ce) = Math.SinCos(e * Math.PI / 180);
      m.Add(Ball(r, GlowMagic, 9, 5).Scale(1, .35, 1).Aim((sa * ce, se * 1.1, ca * ce)).Move(sa * ce * .222, .222 + (se * .212), ca * ce * .222));
    }
    foreach (var s in (int[])[-1, 1]) m.Add(Ball(.025, Ink, 9, 6).Scale(1, 1.5, .5).Tip(-12).Turn(s * 17).Move(s * .062, .286, .206), Ball(.008, Snow.Edge, 5, 4).Move((s * .062) + .010, .304, .220));
    m.Add(Tube(Curve(3, (-.018, .246, .222), (0, .238, .226), (.018, .246, .222)), [.005], Ink, 5));
    // Frilly arms in the middle, stinging ones all around, curling out of the water.
    for (var i = 0; i < 4; i++) m.Add(Tube(Curve(3, (.034, .190, .034), (.058, .120, .040), (.030, .050, .060), (.054, -.030, .050)), Taper(10, .032, .038, .030, .034, .022), i % 2 == 0 ? Blossom : Rose, 6).Turn((i * 90) + 20));
    for (var i = 0; i < 8; i++) {
      double reach = i % 2 == 0 ? 1 : .84, twist = i % 2 == 0 ? .050 : -.044;
      var path = Curve(3, (0, .196, .150), (twist * .4, .080, .205), (twist, -.018, .262 * reach), (twist * 1.6, .022, .350 * reach), (twist * .8, .098, .385 * reach), (0, .118, .350 * reach));
      m.Add(Mesh.Of(Tube(path, Taper(path.Length, .017, .019, .019, .017, .014, .009, .004), i % 2 == 0 ? Tint.Light : Lilac, 5), Ball(.016, GlowMagic, 7, 5).Move(path[^1])).Turn((i * 45) + 22.5));
    }
    return m;
  }

  private static Mesh Puffer() {
    const double Y = .150;
    var m = Mesh.Of(Ball(.215, Straw, 18, 12).Scale(1, .94, 1.04).Repaint((c, n, p) => c.Y > .050 ? Tint : c.Y < -.040 ? Cream : p).Move(0, Y, -.020));
    // Spines point away from the middle, all but in front, where the mouth is.
    var golden = Math.PI * (3 - Math.Sqrt(5));
    for (var i = 0; i < 46; i++) {
      var y = 1 - ((i + .5) * 2 / 46);
      var r = Math.Sqrt(1 - (y * y));
      var d = new V3(r * Math.Cos(golden * i), y, r * Math.Sin(golden * i));
      if (d.Y < -.55 || (d.Z > .74 && Math.Abs(d.Y) < .75)) continue;
      m.Add(Cone(.017, .062, d.Y > .24 ? Cream : Mustard, 5).Aim(d).Move(d.X * .208, Y + (d.Y * .196), (d.Z * .216) - .020));
    }
    foreach (var s in (int[])[-1, 1]) {
      m.Add(Ball(.056, Snow, 12, 8).Move(s * .118, Y + .098, .118), Ball(.030, Ink, 9, 6).Scale(1, 1.2, .6).Tip(-20).Turn(s * 24).Move(s * .136, Y + .112, .160), Ball(.009, Snow.Edge, 5, 4).Move(s * .142, Y + .128, .172));
      // Heavy lids: a slightly bigger ball with only its cap left.
      var lid = Ball(.0605, Tint.Shade, 12, 8);
      lid.Polys.RemoveAll(p => p.Center.Dot((s * .25, .86, -.44)) < .012);
      m.Add(lid.Lined(p => p * .88, p => p.Base).Move(s * .118, Y + .098, .118));
      // Side fins beating the water.
      m.Add(Plate([(0, -.034), (.070, -.074), (.128, -.050), (.146, .004), (.118, .050), (.056, .058), (0, .034)], .018, Coral, .006).Scale(s, 1, 1).Turn(s * 24).Tip(-16).Move(s * .196, Y - .030, -.010));
    }
    // Lips like the muzzle of a cannon, loaded with a ball of water.
    m.Add(Lathe(14, Coral, .010, (.092, -.010, Coral), (.088, .046), (.074, .056, Coral.Light), (.056, .046, Ink), (.050, .010, Ink)).Tip(74).Move(0, Y - .004, .182), Ball(.050, GlowFrost, 11, 7).Move(0, Y + .006, .216));
    foreach (var (x, y, z, r) in ((double, double, double, double)[])[(.050, .222, .300, .015), (-.040, .200, .320, .011), (.010, .252, .318, .009)]) m.Add(Ball(r, GlowFrost, 7, 5).Move(x, y, z));
    m.Add(Tube([(0, Y, -.215), (0, Y, -.285)], [.050, .026], Tint, 8), Plate([(-.020, 0), (.020, 0), (.075, .110), (.036, .098), (0, .122), (-.036, .098), (-.075, .110)], .018, Coral, .006).Turn(90).Tip(-78).Move(0, Y, -.270));
    return m;
  }
}
