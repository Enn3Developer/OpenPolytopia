using ModelForge.Kit;
using static ModelForge.Kit.Paints;
using static ModelForge.Kit.Shapes;
using static ModelForge.Models.Heads;
using static ModelForge.Models.Parts;
using static ModelForge.Models.Special.Handiwork;
using static ModelForge.Models.Units;

namespace ModelForge.Models.Special;

/// <summary>
/// The star signs. Somebody once joined the dots over the forest, and in the morning the dots were standing at the edge of it, asking for directions.
/// </summary>
public sealed class Elyrion() : Edition("elyrion") {
  // The night ------------------------------------------------------------------------------------------------------------------------------

  /// <summary>A star with four points, looking towards +Z.</summary>
  private static Mesh Spark(double r, double thick = .010) => Plate(Star(4, r, r * .33), thick, GlowPearl, thick * .2);

  /// <summary>Joins the dots. Every point of the drawing gets a star, and every pair a line.</summary>
  private static Mesh Sign(V3[] dots, (int A, int B)[] lines, double size = .021, V3? middle = null) {
    var m = new Mesh();
    foreach (var (a, b) in lines) m.Add(Tube(dots[a], dots[b], .0036, Neon.Light, 4));
    for (var i = 0; i < dots.Length; i++) {
      var way = dots[i] - (middle ?? new V3(0, dots[i].Y, 0));
      m.Add(Spark(i % 3 == 0 ? size * 1.30 : size).Turn(Math.Atan2(way.X, way.Z) * 180 / Math.PI).Move(dots[i]));
    }
    return m;
  }

  /// <summary>How far out a turned body is at some height, and a point on it.</summary>
  private static V3 Around(double degrees, double y, double r) => new(Math.Sin(degrees * Math.PI / 180) * r, y, Math.Cos(degrees * Math.PI / 180) * r);

  public override Mesh Head() {
    var m = Ball(R, Navy, 18, 12).Move(_center);
    foreach (var s in _sides) {
      m.Add(Pin(Ball(.0195, GlowPearl, 9, 6).Scale(1, 1.55, .45), s * 22, 2));
      m.Add(Hull(Navy, .006, (s * .128, .150, .012), (s * .128, .090, .014), (s * .132, .120, -.022), (s * .235, .185, -.045), (s * .140, .120, .034)));
      // The antlers of the forest, only that these are made of evening.
      V3[] horn = [(s * .064, .244, -.010), (s * .100, .306, -.024), (s * .088, .376, -.040), (s * .158, .338, -.016)];
      foreach (var (a, b) in ((int, int)[])[(0, 1), (1, 2), (1, 3)]) m.Add(Tube(horn[a], horn[b], .0070, Neon.Light, 5));
      foreach (var (i, r) in ((int, double)[])[(1, .026), (2, .024), (3, .022)]) m.Add(Spark(r, .014).Move(horn[i] + new V3(0, 0, .004)), Ball(r * .36, GlowPearl, 7, 5).Move(horn[i]));
    }
    // A cap in the color of whoever it shines for, and the evening star.
    m.Add(Bowl(Tint, 14, .014, 28), Torus(.139, .0105, Violet, 20, 5).Tip(-28).Move(_center).Move(0, .036, -.020));
    foreach (var (a, e, r) in ((double, double, double)[])[(166, 52, .024), (206, 30, .018), (126, 34, .017), (-124, 58, .020), (-78, 50, .017), (78, 60, .018), (182, 12, .017)]) m.Add(Pin(Spark(r, .006), a, e, R + .016));
    return m.Add(Pin(Spark(.044, .014), 0, 36, R + .013));
  }

  /// <summary>A shirt of night over a skirt of the player's.</summary>
  private static Mesh Body(double wide = 1) => Lathe(14, Tint, .007, (.128 * wide, .04, Tint.Shade), (.134 * wide, .074, Tint), (.112 * wide, .160, Violet), (.104 * wide, .190, Navy), (.107 * wide, .226), (.117 * wide, .302), (.086 * wide, .366), (.05, .392));
  private static Mesh Collar_() => Torus(.070, .0135, Tint.Light, 14, 5).Lift(.374);
  private static readonly V3 _neck = (0, .384, 0);

  private static Mesh Hand(V3 shoulder, V3 hand, double r = .036, Paint? sleeve = null) => Limb(shoulder, hand, sleeve ?? Navy, Navy.Light, r);

  private static Mesh Warrior() {
    // Orion. Three stars in his belt, and all of them are a little proud of it.
    V3 right = (-.190, .230, .104), left = (.166, .230, .114);
    var m = Mesh.Of(Stand(), Body(), Collar_(), Hand((-.105, .330, 0), right), Hand((.105, .330, 0), left));
    for (var i = -1; i <= 1; i++) m.Add(Spark(.030, .012).Roll(8).Turn(i * 28).Move(Around(i * 28, .176 + (i * .010), .1135)));
    m.Add(Sign([Around(-34, .326, .110), Around(30, .318, .112), Around(12, .262, .114), Around(-16, .258, .113)], [(0, 1), (1, 2), (2, 3), (3, 0)], .017));
    var club = Mesh.Of(Lathe(8, Violet.Shade, .008, (.018, -.060), (.022, .060), (.050, .230, Navy), (.056, .290), (.034, .326), (0, .334)), Lathe(8, Gold, .005, (.030, .080), (.032, .098)), Ball(.022, Gold, 8, 5).Lift(-.064));
    for (var i = 0; i < 6; i++) club.Add(Spark(.026, .012).Move(0, .200 + (i % 2 * .070), .052).Turn(i * 60));
    m.Add(club.Tip(-6).Roll(13).Move(right));
    return m.Add(Mesh.Of(Lathe(16, Tint, .008, (.116, 0, Gold), (.116, .022, Gold), (.094, .027, Tint), (.030, .036)).Tip(90), Spark(.074, .016).Move(0, 0, .036), Ball(.018, GlowPearl, 8, 5).Move(0, 0, .042)).Turn(16).Move(left + new V3(.019, .006, .034)));
  }

  /// <summary>The moon on one of its better evenings, as tall as <paramref name="h"/> and bent towards +X.</summary>
  private static (double, double)[] Crescent(double h, double outer, double inner, double shift) {
    var moon = new List<(double, double)>();
    for (var i = 0; i <= 14; i++) { var (sin, cos) = Math.SinCos((-80 + (i * 160.0 / 14)) * Math.PI / 180); moon.Add((cos * outer, sin * h)); }
    for (var i = 14; i >= 0; i--) { var (sin, cos) = Math.SinCos((-80 + (i * 160.0 / 14)) * Math.PI / 180); moon.Add(((cos * inner) - shift, sin * h * .957)); }
    return [.. moon];
  }

  private static Mesh Archer() {
    V3 right = (-.150, .215, .105), left = (.196, .275, .125);
    var m = Mesh.Of(Stand(), Body(.96), Collar_(), Cape(Tint.Shade), Hand((-.100, .330, 0), right, .033), Hand((.100, .330, 0), left, .033));
    m.Add(Sign([Around(-30, .330, .108), Around(18, .300, .113), Around(-8, .236, .106), Around(32, .200, .104), Around(-26, .150, .112), Around(8, .104, .126)], [(0, 1), (1, 2), (2, 3), (3, 4), (4, 5)], .018));
    m.Add(Mesh.Of(Plate(Crescent(.236, .118, .100, .022), .036, GlowPearl, .0025), Tube((.004, -.228, 0), (.004, .228, 0), .0035, Cream, 4), Lathe(8, Gold, .003, (.024, -.030), (.024, .030)).Scale(1, 1, .9).Move(.098, 0, 0)).Turn(-18).Move(left + new V3(-.093, 0, .030)));
    foreach (var (y, r) in ((double, double)[])[(.246, .032), (-.246, .026)]) m.Add(Spark(r, .012).Turn(-18).Move(left + new V3(-.078, y, .026)));
    // The arrow is one of those that you may wish something on, preferably that it misses.
    var arrow = Mesh.Of(Peg(.0065, .25, Birch, 0, 6), Plate([(0, .078), (.013, .020), (.034, .006), (.012, -.006), (0, -.024), (-.012, -.006), (-.034, .006), (-.013, .020)], .016, GlowPearl, .003).Lift(.250));
    foreach (var a in (double[])[0, 90]) arrow.Add(Plate([(-.020, -.012), (0, .006), (.020, -.012), (.020, .036), (0, .056), (-.020, .036)], .007, a == 0 ? Tint.Light : Neon.Light, .002).Turn(a));
    m.Add(arrow.Tip(62).Turn(-18).Move(-.148, .215, .060));
    var quiver = Lathe(8, Violet, .006, (.036, 0, Violet), (.044, .17, Gold), (.044, .186, Violet)).Smooth(false);
    foreach (var (x, z, h) in ((double, double, double)[])[(-.016, .010, .235), (.016, .004, .256), (0, -.016, .222)]) quiver.Add(Peg(.0055, .10, Birch, 0, 5).Move(x, h - .10, z), Spark(.026).Move(x, h, z));
    return m.Add(quiver.Roll(-22).Tip(-10).Move(-.030, .196, -.150));
  }

  private static Mesh FullMoon(double r) {
    // It has always wanted to be good for something.
    var m = Mesh.Of(Lathe(22, Cream.Light, .009, (r, 0, Tint), (r * 1.02, .020, Tint), (r * .90, .030, Cream.Light), (r * .50, .040), (0, .044)).Tip(90));
    foreach (var (x, y, k) in ((double, double, double)[])[(-.42, .30, .23), (.30, .46, .15), (.42, -.12, .20), (-.16, -.36, .17), (.10, .06, .11), (-.56, -.14, .10), (.16, -.62, .11)]) {
      var z = .0425 - (Math.Pow(Math.Sqrt((x * x) + (y * y)), 2) * .014);
      m.Add(Mesh.Of(Torus(r * k, r * .026, Cream.Light, 12, 5).Tip(90), Lathe(12, Birch.Light, 0, (r * k, 0), (r * k, .003)).Tip(90)).Move(x * r, y * r, z));
    }
    return m;
  }

  private static Mesh Defender() {
    V3 right = (-.200, .235, .080), left = (.120, .240, .120);
    var m = Mesh.Of(Stand(), Body(1.08), Collar_(), Lathe(14, Violet, .007, (.116, .250), (.130, .300), (.098, .362), (.060, .378)), Hand((-.112, .320, 0), right, .038), Hand((.112, .320, 0), left, .038), FullMoon(.178).Scale(1, 1.10, 1).Turn(12).Tip(-5).Move(.080, .250, .164));
    foreach (var s in _sides) m.Add(Dome(.058, Tint, 10, 3).Roll(s * -62).Move(s * .100, .316, 0), Spark(.030).Turn(s * 50).Tip(-30).Move(s * .132, .352, .030));
    return m.Add(Mesh.Of(Peg(.0125, .535, Violet.Shade, 0, 7).Lift(-.195), Spark(.062, .018).Scale(.72, 1.35, 1).Lift(.400), Peg(.019, .03, Gold, .004, 8).Lift(.322)).Tip(-3).Roll(4).Move(right));
  }

  private static Mesh Swordsman() {
    V3 right = (-.176, .240, .130), left = (.158, .206, .108);
    var m = Mesh.Of(Stand(), Body(1.06), Collar_(), Hand((-.115, .312, .01), right), Hand((.115, .312, .01), left));
    m.Add(Sign([Around(0, .330, .108), Around(-26, .286, .121), Around(26, .286, .121), Around(0, .236, .114), Around(0, .180, .110)], [(0, 1), (0, 2), (1, 3), (2, 3), (3, 4)], .019));
    foreach (var s in _sides) m.Add(Mesh.Of(Plate(Crescent(.086, .062, .040, .004), .050, Gold, .005)).Roll(s > 0 ? 38 : 142).Move(s * .092, .314, 0), Dome(.054, Tint, 10, 3, .9).Roll(s * -56).Move(s * .104, .312, 0));
    // What it's wrapped in is the tail. It has been following the sword for sixty million miles.
    m.Add(Cape(Tint.Shade, .358, .062, .190));
    foreach (var (x, y, r) in ((double, double, double)[])[(-.060, .290, .024), (.040, .240, .030), (-.024, .180, .022), (.088, .140, .026), (-.100, .110, .030), (.010, .096, .020)]) m.Add(Spark(r).Turn(180).Tip(-14).Move(x, y, -.118 - ((.355 - y) * .165)));
    m.Add(Mesh.Of(Plate([(-.030, .040), (.030, .040), (.044, .210), (.030, .360), (0, .500), (-.030, .360), (-.044, .210)], .026, Violet, .008), Plate([(-.012, .050), (.012, .050), (.020, .220), (0, .440), (-.020, .220)], .032, GlowPearl, .003), Plate([(-.026, .020), (-.050, .200), (-.066, .110)], .018, Neon, .003), Plate([(.026, .020), (.066, .110), (.050, .200)], .018, Neon, .003).Outward(),
      Spark(.062, .022).Lift(.030), Peg(.0135, .066, Violet.Shade, 0, 7).Lift(-.040), Ball(.020, Gold, 8, 5).Lift(-.046)).Tip(-6).Roll(17).Move(right));
    return m;
  }

  /// <summary>A little world, with or without a ring.</summary>
  private static Mesh Planet(double r, Paint one, Paint other, bool ring = false) {
    var m = Lathe(12, one, 0, (0, -r), (r * .60, -r * .80, one), (r * .92, -r * .38, other), (r, -r * .08, one), (r * .94, r * .34, other), (r * .80, r * .60, one), (r * .44, r * .90), (0, r));
    // The ring turns on an axle, like everything that floats around here.
    return ring ? m.Add(Lathe(20, Gold.Light, 0, (r * 1.35, -.002), (r * 1.90, -.002), (r * 1.90, .002), (r * 1.35, .002), (r * 1.35, -.002)).Open(), Tube((-r * 1.42, 0, 0), (r * 1.42, 0, 0), .0032, Gold, 5)).Tip(18).Roll(16) : m;
  }

  private static Mesh MindBender() {
    V3 right = (-.198, .262, .090), left = (.188, .270, .108);
    var m = Mesh.Of(Stand(), Lathe(14, Tint, .007, (.146, .04, Gold), (.150, .066, Tint), (.112, .200), (.100, .290), (.082, .362), (.05, .392)).Front(Navy, 22, .07, .36), Collar(Gold, .070, .376));
    m.Add(Sign([Around(0, .336, .096), Around(-8, .276, .104), Around(9, .226, .110), Around(-7, .166, .124), Around(6, .104, .141)], [(0, 1), (1, 2), (2, 3), (3, 4)], .018));
    foreach (var (at, s) in ((V3, int)[])[(right, -1), (left, 1)]) m.Add(Tube([(s * .096, .328, 0), V3.Lerp((s * .096, .328, 0), at, .45) + new V3(0, .004, 0), V3.Lerp((s * .096, .328, 0), at, .90)], [.036, .044, .062], Tint.Shade, 9), Ball(.034, Navy.Light, 9, 6).Move(at));
    // The whole sky on a stick. The rings can be turned, but then it's Tuesday.
    var sky = Mesh.Of(Staff(.60, .22), Torus(.018, .007, Gold, 10, 5).Lift(.350), Ball(.030, GlowWindow, 10, 7).Lift(.448), Peg(.005, .080, Gold, 0, 5).Lift(.370));
    foreach (var (r, tip, roll) in ((double, double, double)[])[(.066, 20, 12), (.098, -24, 26)]) sky.Add(Torus(r, .0048, Gold, 22, 5).Add(Tube((-r, 0, 0), (r, 0, 0), .0032, Gold, 5).Turn(r < .08 ? 90 : 0)).Tip(tip).Roll(roll).Lift(.448));
    sky.Add(Planet(.017, Tint.Light, Tint).Move(new V3(.066, 0, 0).Rotate((1, 0, 0), 20).Rotate((0, 0, 1), 12) + new V3(0, .448, 0)), Planet(.022, Terracotta, Sand).Move(new V3(-.076, 0, .062).Rotate((1, 0, 0), -24).Rotate((0, 0, 1), 26) + new V3(0, .448, 0)), Planet(.014, Mint, Snow).Move(new V3(.060, 0, -.078).Rotate((1, 0, 0), -24).Rotate((0, 0, 1), 26) + new V3(0, .448, 0)));
    m.Add(sky.Move(right));
    // This one is on loan.
    return m.Add(Peg(.0055, .070, Birch, 0, 6).Move(left + new V3(.004, .020, .006)), Planet(.046, Tint, Cream, true).Move(left + new V3(.004, .124, .008)));
  }

  /// <summary>Not a face: an eclipse, seen from close up.</summary>
  private static Mesh Eclipse(Paint cloth) {
    var m = Mesh.Of(Ball(.140, cloth, 14, 9).Scale(1, 1.02, 1).Move(0, .500, -.010), Tube(Curve(3, (0, .555, -.050), (0, .610, -.120), (0, .585, -.200)), [.108, .090, .072, .054, .036, .018, .001], cloth, 10),
      Ball(.106, Ink.Shade, 14, 8).Scale(1, 1.08, .62).Tip(-14).Move(0, .496, .072), Torus(.108, .021, cloth.Light, 16, 6).Scale(1, 1, 1.10).Tip(76).Move(0, .502, .078), Torus(.0860, .0055, GlowPearl, 24, 5).Scale(1, 1, 1.08).Tip(76).Move(0, .500, .1065));
    foreach (var s in _sides) m.Add(Block(.032, .014, .012, Neon.Light, .002).Roll(s * -14).Tip(-18).Move(s * .034, .506, .1390));
    // For a second one could see it. That second is the one with the daggers.
    return m.Add(Spark(.040, .010).Tip(-14).Move(.060, .562, .116));
  }

  private static Mesh Cloak() {
    var m = Mesh.Of(Stand(), Lathe(14, Navy.Shade, .007, (.156, .04, Tint), (.158, .085, Navy.Shade), (.122, .200), (.112, .292), (.088, .356), (.05, .392)).Front(Tint, 18, .08, .36), Torus(.084, .029, Tint, 14, 6).Scale(1, .85, 1).Lift(.374), Eclipse(Navy.Shade));
    foreach (var (a, y, r) in ((double, double, double)[])[(60, .150, .018), (110, .240, .015), (160, .130, .019), (205, .260, .016), (250, .170, .018), (300, .250, .015), (-32, .120, .016)]) m.Add(Spark(r, .007).Turn(a).Move(Around(a, y, .160 - (Math.Max(0, y - .085) * .30))));
    foreach (var s in _sides) m.Add(Hand((s * .108, .300, .02), (s * .182, .235, .120), .034, Navy.Shade), Dagger(GlowPearl).Roll(s < 0 ? 180 : -14).Tip(s < 0 ? 24 : 18).Move(s * .184, .236, .124));
    return m;
  }

  private static Mesh Twins() {
    // Gemini. They have been back to back since the sky was made, and still argue about who is taller.
    var m = Stand();
    foreach (var s in _sides) {
      Paint one = s < 0 ? Tint : Violet, other = s < 0 ? Navy : Tint, cap = s < 0 ? Tint : Tint.Light;
      var twin = Mesh.Of(Lathe(12, one, .005, (.078, .000, one.Shade), (.084, .022, one), (.066, .108, Gold), (.069, .124, other), (.074, .172), (.052, .214), (.030, .228)));
      V3 near = (-.092, .148, .094), far = (.104, .120, .062);
      twin.Add(Hand((-.062, .188, 0), near, .023, other), Hand((.062, .188, 0), far, .023, other), Dagger(GlowPearl).Scale(.86).Tip(42).Roll(10).Move(near), Dagger(GlowPearl).Scale(.86).Tip(66).Roll(-24).Move(far));
      var head = Ball(R, Navy, 16, 11).Move(_center).Add(Bowl(cap, 16, .014, 24));
      foreach (var k in _sides) head.Add(Pin(Ball(.0215, GlowPearl, 9, 6).Scale(1, 1.55, .45), k * 23, 3), Hull(Navy, .006, (k * .128, .150, .012), (k * .128, .090, .014), (k * .132, .120, -.022), (k * .225, .180, -.045), (k * .140, .120, .034)));
      head.Add(Pin(Spark(.040, .014), 0, 38, R + .020), Tube([(0, .262, -.030), (s * .016, .322, -.036)], [.008], Neon.Light, 5), Spark(.034, .014).Move(s * .020, .336, -.034));
      m.Add(twin.Add(head.Scale(.64).Tip(-10).Move(0, .220, 0)).Turn(s * 34).Move(s * .076, .042 + (s < 0 ? 0 : .010), s * .012));
      if (s > 0) m.Add(Lathe(10, Birch, .003, (.060, 0), (.056, .012)).Move(s * .076, .042, s * .012));
    }
    return m;
  }

  // On something with hooves ---------------------------------------------------------------------------------------------------------------

  private static Mesh Rider() {
    V3 right = (-.168, .385, .058), left = (.085, .385, .080);
    var m = Mesh.Of(LongStand(.195, .285), Horse(Navy, Violet), Hull(Tint, .010, (-.080, .170, -.105), (.080, .170, -.105), (-.080, .170, .050), (.080, .170, .050), (-.056, .278, -.105), (.056, .278, -.105), (-.056, .278, .050), (.056, .278, .050)),
      Seated(Tint, Gold).Move(0, .285, -.035), Torus(.058, .012, Gold, 12, 5).Move(0, .500, -.035), Hand((-.080, .455, -.03), right, .031), Hand((.080, .455, -.03), left, .031));
    foreach (var s in _sides) {
      // Pegasus, before the wings were grown.
      m.Add(Sign([(s * .060, .350, .160), (s * .066, .268, .120), (s * .074, .206, .096), (s * .070, .150, .110)], [(0, 1), (1, 2), (2, 3)], .017), Sign([(s * .070, .238, -.120), (s * .070, .180, -.146), (s * .066, .120, -.112)], [(0, 1), (1, 2)], .017));
      for (var i = 0; i < 4; i++) m.Add(Plate(Petal(.052, .190 - (i * .028), .5), .018, i % 2 == 1 ? Cream : Cream.Light, .006).Turn(90).Tip(-34 - (i * 19)).Roll(s * -26).Move(s * .072, .236 - (i * .010), -.062 - (i * .006)));
      m.Add(Tube(Curve(3, left, (.060, .350, .150), (s * .026, .318, .225)), [.005], Violet.Shade, 4));
    }
    return m.Add(Mesh.Of(Peg(.0125, .56, Violet.Shade, 0, 7).Lift(-.30), Spark(.056, .018).Scale(.72, 1.35, 1).Lift(.318), Peg(.019, .03, Gold, .004, 8).Lift(.242)).Tip(13).Roll(6).Move(right));
  }

  private static Mesh Bull() {
    // Taurus. The horns are two moons, and he is careful with them.
    var m = Mesh.Of(
      Hull(Navy, .016, (-.066, .140, -.160), (.066, .140, -.160), (-.074, .244, -.156), (.074, .244, -.156), (-.036, .278, -.130), (.036, .278, -.130), (-.084, .130, .060), (.084, .130, .060), (-.094, .260, .060), (.094, .260, .060), (-.052, .322, .070), (.052, .322, .070), (-.066, .150, .150), (.066, .150, .150), (-.070, .270, .146), (.070, .270, .146), (-.040, .318, .120), (.040, .318, .120)),
      Hull(Navy.Light, .011, (-.050, .216, .140), (.050, .216, .140), (-.056, .302, .140), (.056, .302, .140), (-.044, .324, .160), (.044, .324, .160), (-.040, .196, .220), (.040, .196, .220), (-.046, .286, .206), (.046, .286, .206), (-.030, .198, .246), (.030, .198, .246), (-.032, .232, .250), (.032, .232, .250)),
      Hull(Violet, .006, (-.032, .194, .238), (.032, .194, .238), (-.032, .228, .240), (.032, .228, .240), (-.026, .198, .262), (.026, .198, .262), (-.026, .222, .262), (.026, .222, .262)), Torus(.017, .0050, Gold, 10, 5).Tip(74).Move(0, .194, .262),
      Tube(Curve(3, (0, .262, -.156), (0, .250, -.196), (0, .150, -.206)), [.012, .011, .010, .009, .008, .007, .007], Navy, 6), Spark(.034, .016).Turn(90).Move(0, .136, -.206), Spark(.030, .012).Tip(-24).Move(0, .300, .200));
    foreach (var s in _sides) {
      m.Add(Tube(Curve(4, (s * .040, .318, .164), (s * .096, .330, .170), (s * .128, .382, .186), (s * .104, .440, .204)), [.020, .020, .019, .018, .017, .015, .013, .011, .009, .007, .005, .003, .001], GlowPearl, 8), Ball(.0105, GlowPearl, 7, 5).Scale(.6, 1.3, 1).Move(s * .0475, .272, .200), Hull(Navy, .005, (s * .050, .306, .160), (s * .050, .284, .160), (s * .052, .294, .140), (s * .100, .284, .140), (s * .060, .292, .172)));
      foreach (var z in (double[])[-.118, .096]) m.Add(Hull(Navy, .009, (s * .024, .190, z - .036), (s * .074, .190, z - .034), (s * .024, .190, z + .036), (s * .074, .190, z + .034), (s * .032, .078, z - .020), (s * .066, .078, z - .020), (s * .032, .078, z + .018), (s * .066, .078, z + .018)), Box(.042, .040, .050, Violet.Shade, .007, .036, .040).Move(s * .049, .040, z));
    }
    return m;
  }

  private static Mesh Knight() {
    V3 right = (-.162, .420, .060), left = (.120, .420, .055);
    var m = Mesh.Of(LongStand(.205, .300), Bull(),
      Hull(Gold, .007, (-.116, .070, -.180), (.116, .070, -.180), (-.112, .070, .106), (.112, .070, .106), (-.110, .094, -.176), (.110, .094, -.176), (-.107, .094, .102), (.107, .094, .102)),
      Hull(Tint, .010, (-.110, .092, -.176), (.110, .092, -.176), (-.107, .092, .102), (.107, .092, .102), (-.084, .272, -.164), (.084, .272, -.164), (-.100, .282, .090), (.100, .282, .090), (-.046, .306, -.136), (.046, .306, -.136), (-.058, .336, .080), (.058, .336, .080)));
    foreach (var s in _sides) m.Add(Sign([(s * .112, .240, .060), (s * .112, .190, .014), (s * .112, .216, -.040), (s * .111, .150, -.080), (s * .112, .130, .040)], [(0, 1), (1, 2), (2, 3), (1, 4)], .021, new V3(0, .2, -.02)), Dome(.050, Gold, 10, 3).Roll(s * -58).Move(s * .078, .506, -.045));
    m.Add(Seated(Violet, Gold).Move(0, .336, -.045), Torus(.060, .014, Gold, 12, 5).Move(0, .551, -.045), Hand((-.088, .500, -.04), right, .032, Violet), Hand((.088, .500, -.04), left, .032, Violet), Lance(GlowPearl).Tip(24).Roll(5).Move(right));
    return m.Add(Mesh.Of(Plate([(-.088, .10), (.088, .10), (.088, .0), (.052, -.075), (0, -.115), (-.052, -.075), (-.088, .0)], .028, Gold, .009), Plate([(-.068, .082), (.068, .082), (.068, .0), (.040, -.06), (0, -.09), (-.040, -.06), (-.068, .0)], .038, Tint, .007).Move(0, 0, .004), Spark(.052, .012).Move(0, .010, .026)).Turn(38).Move(left + new V3(.034, .004, .028)));
  }

  private static Mesh Polytaur() {
    // Sagittarius. He was told to bring one arrow, and nobody said how large.
    var m = Mesh.Of(LongStand(.205, .320), Hull(Navy, .018,
      (-.060, .190, -.265), (.060, .190, -.265), (-.082, .290, -.240), (.082, .290, -.240), (-.044, .338, -.200), (.044, .338, -.200), (-.078, .172, -.090), (.078, .172, -.090), (-.060, .312, -.060), (.060, .312, -.060), (-.090, .240, -.150), (.090, .240, -.150),
      (-.080, .176, .120), (.080, .176, .120), (-.090, .280, .120), (.090, .280, .120), (-.052, .340, .110), (.052, .340, .110), (0, .220, .180), (-.040, .290, .176), (.040, .290, .176)));
    foreach (var (h, a) in ((double, double)[])[(.170, -126), (.130, -108), (.130, -142)]) m.Add(Plate(Petal(.044, h, .6), .016, a == -126 ? Neon.Light : Violet, .004).Tip(a).Move(0, .314, -.226));
    foreach (var s in _sides) {
      m.Add(Hull(Navy, .012, (s * .022, .290, -.262), (s * .094, .280, -.250), (s * .024, .290, -.130), (s * .092, .280, -.140), (s * .036, .150, -.250), (s * .080, .150, -.250), (s * .036, .150, -.196), (s * .080, .150, -.196)));
      m.Add(Tube([(s * .058, .178, -.226), (s * .060, .130, -.262), (s * .058, .068, -.232)], [.029, .022, .018], Navy.Light, 7), Box(.046, .036, .056, Violet, .008, .036, .042).Move(s * .058, .040, -.226));
      if (s < 0) m.Add(Tube([(s * .062, .250, .130), (s * .068, .196, .222), (s * .064, .128, .188)], [.038, .027, .019], Navy.Light, 7), Box(.044, .036, .050, Violet, .008, .034, .040).Tip(26).Move(s * .064, .098, .172));
      else m.Add(Tube([(s * .060, .250, .118), (s * .064, .160, .136), (s * .060, .068, .122)], [.038, .025, .019], Navy.Light, 7), Box(.046, .036, .056, Violet, .008, .036, .042).Move(s * .060, .040, .128));
      m.Add(Sign([(s * .092, .268, .130), (s * .096, .210, -.146), (s * .094, .292, -.214), (s * .084, .186, -.236)], [(1, 2), (1, 3)], .019, new V3(0, .2, -.05)));
    }
    m.Add(Lathe(12, Tint, .006, (.074, .300, Gold), (.072, .322, Tint), (.084, .418), (.062, .484), (.042, .516)).Move(0, 0, .118), Torus(.054, .012, Gold, 12, 5).Move(0, .502, .118));
    m.Add(Hull(Tint, .010, (-.094, .214, -.110), (.094, .214, -.110), (-.096, .214, .070), (.096, .214, .070), (-.074, .322, -.110), (.074, .322, -.110), (-.074, .346, .070), (.074, .346, .070), (-.050, .340, -.110), (.050, .340, -.110), (-.050, .356, .060), (.050, .356, .060)));
    foreach (var s in _sides) m.Add(Sign([(s * .100, .310, .040), (s * .102, .262, .000), (s * .102, .236, -.070)], [(0, 1), (1, 2)], .020, new V3(0, .2, 0)));
    V3 right = (-.176, .384, .198), left = (.156, .372, .180);
    m.Add(Hand((-.074, .452, .120), right, .030), Hand((.074, .452, .120), left, .030));
    var arrow = Mesh.Of(Peg(.0130, .62, Violet.Shade, 0, 7).Lift(-.300), Plate([(0, .150), (.020, .070), (.066, .000), (.020, .022), (0, .010), (-.020, .022), (-.066, .000), (-.020, .070)], .026, GlowPearl, .005).Lift(.300), Peg(.020, .030, Gold, .004, 8).Lift(.288));
    foreach (var a in (double[])[0, 90]) arrow.Add(Plate([(-.034, -.020), (0, .010), (.034, -.020), (.034, .060), (0, .094), (-.034, .060)], .010, a == 0 ? Tint : Tint.Light, .003).Turn(a).Lift(-.290));
    m.Add(arrow.Tip(-2).Roll(9).Move(right));
    return m.Add(Mesh.Of(Lathe(14, Tint, .006, (.092, 0, Gold), (.092, .018, Gold), (.074, .022, Tint), (.024, .028)).Tip(90), Plate(Crescent(.062, .056, .030, .004), .012, GlowPearl, .002).Move(-.022, 0, .030)).Turn(34).Move(left + new V3(.018, .002, .024)));
  }

  private static Mesh Catapult() {
    // Libra. Justice is blind, but she has a very good arm.
    var m = new Mesh();
    foreach (var s in _sides) {
      m.Add(Block(.036, .046, .47, Violet.Shade, .009).Move(s * .105, .118, 0));
      foreach (var z in (double[])[-.150, .150]) m.Add(Lathe(14, Navy, .005, (.082, -.017, Gold), (.082, .017, Navy), (.064, .017, Violet), (.062, .013)).Roll(s * -90).Move(s * .126, .082, z), Spark(.074, .010).Turn(90).Move(s * .141, .082, z), Ball(.016, Gold, 8, 5).Move(s * .146, .082, z));
      m.Add(Tube((s * .098, .130, .105), (s * .040, .430, .000), .017, Violet.Shade, 7), Tube((s * .098, .130, -.105), (s * .040, .430, .000), .017, Violet.Shade, 7));
      m.Add(Mesh.Of(Plate([(-.094, 0), (.094, 0), (.074, .124), (-.074, .124)], .020, Tint, .006), Sign([(-.052, .030, .011), (0, .052, .011), (.052, .030, .011), (0, .096, .011)], [(0, 1), (1, 2), (1, 3)], .018, new V3(0, 0, -9))).Turn(s * 90).Move(s * .126, .138, 0));
    }
    foreach (var z in (double[])[-.195, .195]) m.Add(Block(.25, .040, .040, Violet, .008).Move(0, .118, z));
    m.Add(Lathe(12, Gold, .005, (.050, -.050), (.050, .050)).Roll(90).Move(0, .448, 0), Spark(.050, .012).Turn(90).Move(.056, .448, 0), Spark(.050, .012).Turn(90).Move(-.056, .448, 0));
    // The beam: one side is heavier, and that's never an accident.
    V3 low = (0, .336, .190), high = (0, .560, -.190);
    m.Add(Tube([low, (0, .448, 0), high], [.013, .021, .013], Gold, 8), Ball(.018, Gold, 8, 5).Move(low), Ball(.018, Gold, 8, 5).Move(high));
    foreach (var (at, drop) in ((V3, double)[])[(low, .124), (high, .104)]) {
      for (var i = 0; i < 3; i++) m.Add(Tube(at, at + new V3(Math.Sin(i * Math.Tau / 3) * .066, -drop, Math.Cos(i * Math.Tau / 3) * .066), .0038, Gold, 4));
      m.Add(Lathe(14, Gold, .004, (.024, -.030), (.058, -.014), (.076, .008), (.070, .010, Gold.Shade), (.050, -.006), (0, -.016)).Move(at + new V3(0, -drop, 0)));
    }
    m.Add(Planet(.044, Tint, Tint.Light).Move(low + new V3(0, -.096, 0)), Rock(.042, .042, .042, 18, 5, GlowPearl, .003).Move(high + new V3(0, -.072, 0)));
    foreach (var turn in (double[])[0, 90]) m.Add(Spark(.074, .012).Turn(turn).Move(high + new V3(0, -.070, 0)));
    return m.Add(Flag(.30, .15, .095).Move(.105, .140, -.195));
  }

  // The dragon -----------------------------------------------------------------------------------------------------------------------------

  private static Mesh DragonEgg() {
    // Astronomers have a name for this one. They'll have to think of another.
    var m = Mesh.Of(Stand(.235), Lathe(12, Gold, .005, (.062, .040), (.050, .058), (.026, .070)), Peg(.014, .080, Birch, .002, 8).Lift(.060));
    const double r = .158, y = .286;
    var ball = Lathe(20, Tint, 0, (0, -r), (r * .44, -r * .90, Tint.Light), (r * .72, -r * .69, Tint), (r * .92, -r * .40, Cream), (r * .985, -r * .17, Tint.Light), (r, r * .06, Tint), (r * .95, r * .31, Tint.Light), (r * .84, r * .54, Tint), (r * .62, r * .78, Tint.Light), (r * .34, r * .94, Tint), (0, r));
    m.Add(ball.Add(Lathe(26, Gold.Light, 0, (r * 1.22, -.004), (r * 1.34, -.004, Tint.Shade), (r * 1.38, -.004, Tint), (r * 1.58, -.004), (r * 1.58, .004, Tint), (r * 1.38, .004, Tint.Shade), (r * 1.34, .004, Gold.Light), (r * 1.22, .004), (r * 1.22, -.004)).Open(), Tube((-r * 1.26, 0, 0), (r * 1.26, 0, 0), .0038, Gold, 5)).Tip(16).Roll(-14).Move(0, y, 0));
    // It's hatching, and the light is on.
    (double A, double E)[] crack = [(-34, 34), (-16, 20), (-22, 6), (-4, -4), (6, 14), (20, 2), (34, 12)];
    V3 On_((double A, double E) p) => new V3(Math.Sin(p.A * Math.PI / 180) * Math.Cos(p.E * Math.PI / 180), Math.Sin(p.E * Math.PI / 180), Math.Cos(p.A * Math.PI / 180) * Math.Cos(p.E * Math.PI / 180)) * (r + .001) + new V3(0, y + .040, 0);
    V3 Skin(V3 p) => ((p - new V3(0, y, 0)).Unit * (r + .002)) + new V3(0, y, 0);
    for (var i = 0; i + 1 < crack.Length; i++) m.Add(Tube([Skin(On_(crack[i])), Skin(V3.Lerp(On_(crack[i]), On_(crack[i + 1]), .5)), Skin(On_(crack[i + 1]))], [i == 0 ? .004 : .010, .010, i == crack.Length - 2 ? .004 : .010], GlowPearl, 5));
    // A small moon, in case that it's afraid at night.
    m.Add(Tube([(.150, .040, .110), (.176, .150, .130), (.186, .236, .136)], [.0070], Birch, 6), Ball(.034, Cream.Light, 10, 7).Move(.188, .262, .137), Ball(.010, Birch.Light, 6, 4).Scale(1, 1, .4).Move(.180, .270, .168));
    foreach (var (x, h, z, k) in ((double, double, double, double)[])[(-.176, .150, .100, .032), (-.150, .230, -.140, .026)]) m.Add(Tube((x, .040, z), (x, h, z), .0050, Birch, 5), Spark(k, .012).Turn(x < -.16 ? -40 : 220).Move(x, h + .016, z));
    return m;
  }

  private static Mesh BabyDragon() {
    // Half of a shooting star. The other half are its parents' nerves.
    var m = Mesh.Of(FlightStand(.340), Lathe(14, Navy, 0, (.030, .275), (.086, .305), (.112, .368), (.100, .432), (.068, .486), (.046, .512)).Tip(8).Move(0, 0, -.055), Ball(.094, Violet, 14, 9).Scale(.82, 1.02, .72).Tip(6).Move(0, .376, .058),
      Ball(.128, Navy, 16, 11).Scale(1.04, .94, 1).Move(0, .590, .030), Hull(Navy, .014, (-.070, .560, .100), (.070, .560, .100), (-.064, .618, .110), (.064, .618, .110), (-.052, .548, .182), (.052, .548, .182), (-.044, .594, .186), (.044, .594, .186)));
    m.Add(Sign([(-.030, .432, .108), (.034, .410, .118), (.004, .366, .126), (.040, .326, .110), (-.030, .310, .104)], [(0, 1), (1, 2), (2, 3), (2, 4)], .020, new V3(0, .37, -.3)));
    foreach (var s in _sides) {
      m.Add(Ball(.027, GlowPearl, 10, 7).Scale(1, 1.45, .5).Tip(-14).Turn(s * 26).Move(s * .058, .632, .134), Ball(.0125, Ink, 8, 5).Scale(1, 1.5, .5).Tip(-14).Turn(s * 26).Move(s * .054, .630, .1475));
      m.Add(Ball(.008, Ink, 6, 4).Move(s * .020, .584, .188), Ball(.019, Rose, 8, 5).Scale(1, .7, .3).Turn(s * 50).Move(s * .096, .586, .112));
      m.Add(Tube([(s * .046, .694, -.006), (s * .070, .756, -.030)], [.0095], Neon.Light, 6), Spark(.036, .016).Move(s * .074, .772, -.032), Plate([(0, -.024), (.070, .004), (.108, .052), (.058, .050), (.040, .078), (0, .034)], .014, Tint, .005).Scale(s, 1, 1).Outward().Turn(s * 24).Move(s * .114, .612, -.020));
      m.Add(Tube([(s * .076, .418, .008), (s * .110, .384, .060), (s * .086, .374, .104)], [.026, .023, .021], Navy.Light, 7), Ball(.024, Navy.Light, 8, 5).Move(s * .084, .374, .110), Ball(.044, Navy, 10, 7).Scale(.9, 1, 1.1).Move(s * .066, .318, .000), Hull(Navy.Light, .007, (s * .040, .262, -.010), (s * .092, .262, -.010), (s * .036, .262, .060), (s * .100, .262, .062), (s * .046, .304, -.004), (s * .086, .304, -.004)));
      m.Add(DragonWing(.300, Tint, Violet).Scale(s, 1, 1).Outward().Turn(s * 16).Tip(-24).Move(s * .054, .470, -.066));
    }
    // The tail is what one sees of them from down here.
    foreach (var (a, h, paint) in ((double, double, Paint)[])[(-30, .170, Neon), (30, .170, Neon), (0, .230, GlowPearl), (-14, .200, Tint.Light), (14, .200, Tint.Light)]) m.Add(Plate(Petal(.052, h, .30), .018, paint, .005).Roll(a).Tip(-112).Move(0, .336 + (Math.Abs(a) > 20 ? -.012 : Math.Abs(a) > 5 ? -.006 : 0), -.110));
    foreach (var (y, z, k) in ((double, double, double)[])[(.696, -.046, .9), (.600, -.114, 1), (.480, -.076, .9)]) m.Add(Spark(.030 * k, .014).Turn(90).Move(0, y, z));
    return m;
  }

  private static Mesh FireDragon() {
    // Draco. Between two stars there's nothing but a line, and he is very sensitive about it.
    var neck = Curve(4, (0, .430, .060), (0, .520, .130), (0, .640, .120), (0, .720, .170));
    var tail = Curve(5, (0, .420, -.170), (.010, .340, -.290), (.090, .250, -.350), (.200, .250, -.310), (.262, .330, -.250));
    var m = Mesh.Of(Hull(Navy, .020, (-.070, .335, .080), (.070, .335, .080), (-.112, .420, .060), (.112, .420, .060), (-.076, .505, .040), (.076, .505, .040), (-.050, .400, .140), (.050, .400, .140), (0, .350, .130), (-.060, .350, -.170), (.060, .350, -.170), (-.082, .410, -.140), (.082, .410, -.140), (-.046, .478, -.150), (.046, .478, -.150), (0, .400, -.220)),
      Tube(neck, Taper(neck.Length, .092, .076, .060, .056), Navy, 11), Tube(tail, Taper(tail.Length, .076, .056, .040, .026, .012), Navy, 9), Spark(.110, .026).Scale(.8, 1.2, 1).Roll(-24).Tip(20).Move(.272, .356, -.246),
      Hull(Navy, .016, (-.068, .706, .120), (.068, .706, .120), (-.074, .772, .130), (.074, .772, .130), (-.044, .806, .150), (.044, .806, .150), (-.056, .706, .230), (.056, .706, .230), (-.052, .764, .250), (.052, .764, .250)), Hull(Navy, .012, (-.052, .706, .220), (.052, .706, .220), (-.050, .760, .230), (.050, .760, .230), (-.034, .704, .345), (.034, .704, .345), (-.030, .742, .345), (.030, .742, .345)),
      Hull(Violet, .010, (-.048, .676, .190), (.048, .676, .190), (-.044, .694, .200), (.044, .694, .200), (-.028, .620, .300), (.028, .620, .300), (-.026, .640, .310), (.026, .640, .310)),
      // What it breathes used to be a sun.
      Rock(.036, .032, .058, 16, 8, GlowPearl, .003).Move(0, .676, .270), Rock(.024, .020, .034, 12, 3, Neon.Light, .002).Move(.008, .668, .330), Spark(.034, .014).Move(-.002, .680, .364));
    // His spine, as it's drawn in the books: chest, neck, and all the way to the end of the tail.
    foreach (var s in _sides) {
      var girth = Taper(neck.Length, .092, .076, .060, .056);
      V3 Side(int i) => neck[i] + new V3(s * (girth[i] + .002), 0, 0);
      m.Add(Sign([Side(0), Side(3), Side(6), Side(9), Side(neck.Length - 1)], [(0, 1), (1, 2), (2, 3), (3, 4)], .030, new V3(0, .5, .1)));
      m.Add(Sign([(s * .104, .440, .050), (s * .094, .430, -.060), (s * .078, .420, -.160)], [(0, 1), (1, 2)], .030, new V3(0, .43, -.05)));
      m.Add(Hull(GlowPearl, .002, (s * .056, .752, .218), (s * .070, .766, .176), (s * .058, .776, .206), (s * .074, .748, .196)), Hull(Navy.Light, .006, (s * .040, .786, .232), (s * .078, .770, .218), (s * .050, .800, .160), (s * .086, .782, .150), (s * .066, .796, .190)).Move(s * -.006, -.009, 0));
      V3[] horn = [(s * .050, .778, .148), (s * .086, .858, .066), (s * .098, .884, -.024), (s * .134, .930, -.074)];
      for (var i = 0; i < 3; i++) m.Add(Tube(horn[i], horn[i + 1], .0100 - (i * .0014), Neon.Light, 6), Spark(.036 - (i * .003), .016).Move(horn[i + 1]));
      m.Add(Hull(Tint, .005, (s * .068, .740, .130), (s * .074, .772, .130), (s * .066, .720, .150), (s * .160, .768, .052), (s * .130, .716, .078), (s * .070, .744, .110)));
      foreach (var (x, y, z) in ((double, double, double)[])[(.026, .708, .336), (.034, .708, .300), (.042, .708, .262)]) m.Add(Cone(.0085, .026, Snow, 4).Tip(180).Move(s * x, y, z));
      m.Add(Ball(.066, Navy, 10, 7).Scale(.8, 1.1, 1.1).Move(s * .084, .372, -.110), Tube([(s * .090, .350, -.110), (s * .100, .284, -.070), (s * .092, .262, -.020)], [.040, .027, .024], Navy.Light, 8), Tube([(s * .092, .400, .080), (s * .128, .330, .110), (s * .096, .300, .170)], [.036, .026, .022], Navy.Light, 8));
      foreach (var (x, y, z) in ((double, double, double)[])[(.092, .258, -.014), (.096, .296, .176)]) for (var i = -1; i <= 1; i++) m.Add(Cone(.011, .044, GlowPearl, 5).Tip(104).Turn(i * 24).Move(s * (x + (i * .014)), y, z));
      var wing = DragonWing(.440, Tint, Violet, .014);
      foreach (var (x, y, r) in ((double, double, double)[])[(.340, .400, .050), (1, .300, .044), (.800, -.100, .040), (.460, -.240, .036)]) wing.Add(Spark(.440 * r * 1.7, .022).Move(.440 * x, .440 * y, 0));
      m.Add(wing.Roll(14).Scale(s, 1, 1).Outward().Turn(s * 16).Tip(-28).Move(s * .070, .494, -.040));
    }
    m.Add(Sign([.. ((int[])[3, 7, 11, 15]).Select(i => tail[i] + new V3(0, Taper(tail.Length, .076, .056, .040, .026, .012)[i] + .002, 0))], [(0, 1), (1, 2), (2, 3)], .028));
    foreach (var (y, z, k) in ((double, double, double)[])[(.798, .142, .8), (.752, .100, 1), (.680, .050, 1.1), (.594, .046, 1.2), (.520, -.020, 1.3), (.500, -.100, 1.2), (.462, -.190, 1.1)]) m.Add(Hull(Tint.Light, .003, (-.012 * k, y, z + (.030 * k)), (.012 * k, y, z + (.030 * k)), (-.012 * k, y - (.030 * k), z - (.016 * k)), (.012 * k, y - (.030 * k), z - (.016 * k)), (0, y + (.046 * k), z - (.040 * k))));
    return FlightStand(.390, .215).Add(m.Scale(1.10).Lift(-.020));
  }

  // The river up there ---------------------------------------------------------------------------------------------------------------------

  private static Mesh Crew(double k) => Mesh.Of(Lathe(14, Tint, .007, (.126, 0, Tint.Shade), (.132, .032, Tint), (.104, .150, Navy), (.107, .186), (.117, .262), (.086, .326), (.05, .352)), Torus(.066, .013, Tint.Light, 12, 5).Lift(.334), Hand((-.10, .290, 0), (-.110, .190, .105)), Hand((.10, .290, 0), (.110, .190, .105))).Scale(k);
  private static Mesh Pole(double h, double r = .016) => Mesh.Of(Lathe(8, Violet.Shade, .003, (r, 0), (r * .7, h)), Spark(.034, .014).Lift(h + .012));

  /// <summary>Lines and stars on the wind side of a sail that hangs with the middle of its foot at the origin.</summary>
  private static Mesh Stitched(double w, double h, double belly, (double U, double V)[] dots, (int, int)[] lines, double size) =>
    Sign([.. dots.Select(d => new V3(d.U * w / 2 * (1 - (.12 * d.V)), d.V * h, (belly * (1 - (d.U * d.U * .85)) * Math.Sin(Math.PI * ((d.V * .86) + .07))) + .006))], lines, size, new V3(0, 0, -9));

  private static Mesh Raft() {
    // The moon, on its day off.
    var side = new List<(double, double)>();
    for (var i = 0; i <= 14; i++) { var (sin, cos) = Math.SinCos((-82 + (i * 164.0 / 14)) * Math.PI / 180); side.Add((sin * .270, .150 - (cos * .215))); }
    for (var i = 14; i >= 0; i--) { var (sin, cos) = Math.SinCos((-82 + (i * 164.0 / 14)) * Math.PI / 180); side.Add((sin * .236, .162 - (cos * .118))); }
    var m = Mesh.Of(Plate([.. side], .260, Cream.Light, .014).Turn(90));
    foreach (var s in _sides) foreach (var (z, y, r) in ((double, double, double)[])[(-.110, .020, .026), (.030, .006, .032), (.140, .036, .020), (-.030, -.014, .016)]) m.Add(Lathe(12, Birch.Light, .002, (r, 0), (r, .003)).Roll(s * -90).Move(s * .1300, y, z));
    m.Add(Block(.200, .016, .230, Violet, .005).Move(0, .072, 0), Pole(.52).Move(0, .064, -.128), Yard(.32).Repaint(Gold).Move(0, .550, -.118), Sail(.30, .300, .050, Tint).Move(0, .240, -.110), Stitched(.30, .300, .050, [(-.50, .74), (.02, .62), (.52, .78), (.16, .30), (-.40, .22)], [(0, 1), (1, 2), (1, 3), (3, 4)], .022).Move(0, .240, -.110));
    foreach (var (z, y) in ((double, double)[])[(.262, .160), (-.262, .160)]) m.Add(Spark(.040, .016).Turn(z > 0 ? 0 : 180).Move(0, y + .001, z * 1.01));
    m.Add(Crew(.76).Move(0, .078, .070));
    // The oar goes through the right hand and into the water.
    V3 hand = (new V3(-.110, .190, .105) * .76) + new V3(0, .078, .070), low = (-.262, .040, .196);
    return m.Add(Mesh.Of(Peg(.011, .42, Violet.Shade, 0, 6), Plate(Crescent(.070, .058, .034, .004), .016, GlowPearl, .003).Roll(-90).Move(0, -.004, 0)).Aim(hand - low).Move(low));
  }

  private static Mesh Scout() {
    // Whoever sees it may wish something. Those on board wish for a slower one.
    var m = Boat(.54, .118, .096, Navy, Tint, .08, .05);
    m.Add(Spark(.094, .030).Move(0, .176, .280), Rock(.034, .034, .034, 16, 4, GlowPearl, .003).Move(0, .176, .280));
    foreach (var (a, h, paint) in ((double, double, Paint)[])[(-26, .150, Neon), (26, .150, Neon), (0, .190, GlowPearl), (-13, .170, Tint.Light), (13, .170, Tint.Light)]) m.Add(Plate(Petal(.046, h, .30), .016, paint, .004).Roll(a).Tip(-66).Move(0, .130 - (Math.Abs(a) > 20 ? .008 : Math.Abs(a) > 5 ? .004 : 0), -.224));
    foreach (var s in _sides) m.Add(Sign([(s * .104, .046, .130), (s * .122, .030, .030), (s * .120, .052, -.080), (s * .100, .034, -.170)], [(0, 1), (1, 2), (2, 3)], .021, new V3(0, .04, -.02)));
    m.Add(Pole(.58).Move(0, .08, -.070), Mesh.Of(Plate([(.020, .010), (.300, .055), (.190, .235), (.020, .470)], .018, Tint, .006), Sign([(.060, .080, .012), (.230, .090, .012), (.150, .170, .012), (.070, .240, .012), (.050, .360, .012)], [(0, 2), (1, 2), (2, 3), (3, 4)], .022, new V3(0, 0, -9)), Sign([(.060, .080, -.012), (.230, .090, -.012), (.150, .170, -.012), (.070, .240, -.012)], [(0, 2), (1, 2), (2, 3)], .022, new V3(0, 0, 9))).Turn(62).Move(0, .150, -.070).Wind(p => .18), Tube((0, .162, -.070), (.1471, .205, -.3466), .0115, Gold, 6));
    return m.Add(Crew(.64).Move(0, .088, .070));
  }

  private static Mesh Oars(int pairs, double from, double step, double wide) {
    var m = new Mesh();
    for (var i = 0; i < pairs; i++) foreach (var s in _sides) m.Add(Tube((s * wide, .078, from + (i * step)), (s * (wide + .145), -.028, from - .038 + (i * step)), .0075, Gold.Shade, 5), Block(.056, .010, .032, Gold, .003).Roll(s * -36).Move(s * (wide + .161), -.036, from - .042 + (i * step)));
    return m;
  }

  private static Mesh Rammer() {
    // Capricorn: a goat in front and a fish behind. In between there's an argument.
    var m = Boat(.62, .140, .110, Navy, Tint, .10, .08);
    var goat = Mesh.Of(Hull(Navy.Light, .012, (-.046, -.040, -.060), (.046, -.040, -.060), (-.056, .060, -.060), (.056, .060, -.060), (-.050, .072, .010), (.050, .072, .010), (-.040, -.030, .050), (.040, -.030, .050), (-.030, -.036, .118), (.030, -.036, .118), (-.028, .010, .122), (.028, .010, .122)), Hull(Cream, .005, (-.016, -.030, .080), (.016, -.030, .080), (-.012, -.036, .100), (.012, -.036, .100), (0, -.094, .100)), Spark(.032, .014).Tip(-30).Move(0, .070, .034));
    foreach (var s in _sides) {
      goat.Add(Ball(.0110, GlowPearl, 7, 5).Scale(.6, 1.3, 1).Move(s * .0515, .030, .006), Ball(.006, Ink, 5, 4).Move(s * .015, -.006, .122), Hull(Navy, .004, (s * .052, .054, -.020), (s * .052, .030, -.020), (s * .054, .044, -.042), (s * .106, .034, -.036), (s * .062, .042, -.008)));
      goat.Add(Tube(Curve(4, (s * .030, .072, -.006), (s * .062, .136, -.050), (s * .092, .098, -.112), (s * .100, .026, -.096), (s * .106, .014, -.030), (s * .112, .056, .000)), [.027, .027, .026, .026, .025, .024, .023, .022, .021, .020, .019, .018, .016, .015, .013, .011, .009, .007, .005, .003, .001], Gold, 8));
    }
    m.Add(goat.Tip(10).Move(0, .110, .330), Hull(Gold, .009, (-.046, -.020, .270), (.046, -.020, .270), (-.040, .056, .280), (.040, .056, .280), (0, .010, .432), (0, -.010, .412), (0, .040, .404)));
    // The fish.
    m.Add(Tube(Curve(4, (0, .110, -.250), (0, .170, -.330), (0, .270, -.350)), [.074, .070, .065, .058, .050, .042, .034, .027, .021], Navy, 9));
    foreach (var s in _sides) m.Add(Plate([(0, 0), (.036, .040), (.112, .070), (.076, .100), (.090, .150), (.030, .096), (0, .050)], .020, Tint, .006).Scale(s, 1, 1).Outward().Tip(-8).Move(0, .258, -.350), Sign([(s * .118, .040, .150), (s * .138, .056, .040), (s * .136, .030, -.070), (s * .112, .056, -.190)], [(0, 1), (1, 2), (2, 3)], .021, new V3(0, .04, 0)));
    m.Add(Oars(3, -.140, .092, .116), Pole(.54, .018).Move(0, .09, -.080), Yard(.38).Repaint(Gold).Move(0, .590, -.066), Sail(.36, .310, .076, Tint).Move(0, .275, -.058), Stitched(.36, .310, .076, [(-.62, .80), (-.10, .62), (.46, .76), (.62, .40), (.06, .30), (-.40, .20)], [(0, 1), (1, 2), (2, 3), (1, 4), (4, 5)], .024).Move(0, .275, -.058));
    return m.Add(Crew(.64).Move(0, .100, .130));
  }

  private static Mesh Bomber() {
    // Aquarius. The jug is never empty, and he has never said sorry.
    var m = Boat(.62, .180, .124, Navy, Tint, .09, .08).Add(Lathe(14, Gold, .007, (.108, 0), (.100, .030)).Move(0, .128, .085));
    var jug = Mesh.Of(Lathe(14, Violet, .007, (.040, -.070, Gold), (.052, -.056, Violet), (.078, .010), (.082, .060, Gold), (.081, .076, Violet), (.064, .130), (.042, .170, Gold), (.046, .186, Violet), (.062, .214, Gold), (.066, .222, Gold), (.050, .222, Ink), (.036, .186, Ink), (0, .186, Ink)), Rock(.034, .030, .034, 14, 7, GlowPearl, .003).Lift(.216), Spark(.066, .014).Lift(.236), Spark(.066, .014).Turn(90).Lift(.236));
    foreach (var s in _sides) {
      jug.Add(Tube(Curve(3, (s * .050, .176, 0), (s * .104, .160, 0), (s * .078, .080, 0)), [.011], Gold, 6));
      m.Add(Hull(Violet.Shade, .007, (s * .072, .150, .010), (s * .072, .150, .140), (s * .098, .150, .010), (s * .098, .150, .140), (s * .072, .232, .050), (s * .098, .232, .050), (s * .072, .232, .100), (s * .098, .232, .100)));
      m.Add(Sign([(s * .150, .050, .120), (s * .180, .034, .020), (s * .178, .060, -.080), (s * .152, .034, -.190)], [(0, 1), (1, 2), (2, 3)], .023, new V3(0, .04, 0)));
    }
    m.Add(jug.Add(Sign([Around(0, .046, .084), Around(30, .010, .080), Around(-28, .014, .080)], [(0, 1), (0, 2)], .024)).Tip(40).Move(0, .206, .066));
    foreach (var (x, y, z) in ((double, double, double)[])[(-.110, .160, -.020), (-.070, .160, -.050), (-.110, .160, -.084)]) m.Add(Rock(.028, .028, .028, 14, (int)(x * -100), GlowPearl, .003).Move(x, y, z));
    m.Add(Pole(.54, .017).Move(0, .11, -.280), Yard(.34).Repaint(Gold).Move(0, .610, -.267), Sail(.32, .290, .040, Tint).Move(0, .320, -.260), Stitched(.32, .290, .040, [(-.70, .52), (-.36, .70), (0, .50), (.36, .70), (.70, .52), (-.36, .30), (0, .22), (.36, .30)], [(0, 1), (1, 2), (2, 3), (3, 4), (5, 6), (6, 7)], .021).Move(0, .320, -.260));
    return m.Add(Crew(.66).Move(.088, .122, -.072));
  }

  /// <summary>Where one sits at night with the roof open: a drum, a dome with a slit, and brass that looks out of it.</summary>
  private static Mesh Observatory(double r, double h) {
    var m = Mesh.Of(Lathe(14, Cream, .006, (r * 1.06, 0, Violet), (r * 1.06, h * .14, Cream), (r, h * .16), (r, h * .84, Gold), (r * 1.10, h * .88, Gold), (r * 1.10, h)), Lathe(16, Tint, 0, [.. Enumerable.Range(0, 7).Select(i => new Ring(i == 6 ? 0 : r * 1.04 * Math.Cos(i * Math.PI / 12), h + (r * 1.04 * Math.Sin(i * Math.PI / 12)), i % 2 == 0 ? Tint : Tint))]));
    // The slit, from the front to the top, with the light that one isn't supposed to have on.
    var slit = new List<V3>();
    for (var i = 0; i <= 6; i++) slit.Add(new V3(0, h + (r * 1.055 * Math.Sin(i * 13.5 * Math.PI / 180)), r * 1.055 * Math.Cos(i * 13.5 * Math.PI / 180)));
    for (var i = 0; i + 1 < slit.Count; i++) { V3 a = slit[i], b = slit[i + 1], n = ((a + b) * .5 - new V3(0, h, 0)).Unit * .006; m.Add(Hull(GlowWindow, .001, a + new V3(-r * .20, 0, 0) - n, a + new V3(r * .20, 0, 0) - n, b + new V3(-r * .20, 0, 0) - n, b + new V3(r * .20, 0, 0) - n, a + new V3(-r * .20, 0, 0) + n, a + new V3(r * .20, 0, 0) + n, b + new V3(-r * .20, 0, 0) + n, b + new V3(r * .20, 0, 0) + n)); }
    foreach (var s in _sides) m.Add(Tube([.. slit.Select(p => p + new V3(s * r * .24, 0, 0))], [r * .055], Gold, 5));
    return m.Add(Lathe(10, Brass, .004, (r * .15, r * .30, Brass), (r * .15, r * .86, Gold), (r * .19, r * .90, Brass), (r * .19, r * 1.34, Gold), (r * .23, r * 1.40, Gold), (r * .23, r * 1.52, Ink), (r * .17, r * 1.51, GlowPearl), (0, r * 1.51)).Tip(48).Lift(h + (r * .04)));
  }

  private static Mesh Juggernaut() {
    // The Argo. It has been through a lot of water, and through a lot of nothing.
    var m = Boat(.86, .215, .185, Navy, Tint, .15, .12);
    m.Add(Hull(Gold, .013, (-.075, -.03, .335), (.075, -.03, .335), (-.066, .105, .350), (.066, .105, .350), (0, .035, .565), (0, -.015, .530), (0, .090, .520)));
    foreach (var s in _sides) {
      m.Add(Sign([(s * .150, .110, .290), (s * .196, .070, .180), (s * .212, .108, .060), (s * .214, .064, -.060), (s * .206, .108, -.180), (s * .184, .070, -.290)], [(0, 1), (1, 2), (2, 3), (3, 4), (4, 5)], .031, new V3(0, .08, 0)));
      foreach (var z in (double[])[-.10, .06]) m.Add(Lathe(8, Gold, .004, (.026, 0), (.022, .070), (.030, .085, Ink), (.018, .086, GlowPearl), (0, .086)).Roll(s * -90).Move(s * .175, .170, z));
    }
    m.Add(Box(.290, .060, .226, Violet, .010).Move(0, .190, -.3135), Observatory(.100, .124).Move(0, .250, -.318));
    foreach (var s in _sides) m.Add(Observatory(.042, .070).Move(s * .116, .250, -.236));
    // Whoever is at the bow points the way: always the same one, and he's always right.
    m.Add(Tube(Curve(3, (0, .290, .320), (0, .360, .390), (0, .430, .390)), [.026, .025, .023, .021, .018, .015, .012], Gold, 7), Spark(.088, .030).Move(0, .480, .390), Rock(.030, .030, .030, 16, 6, GlowPearl, .003).Move(0, .480, .390));
    m.Add(Pole(.52, .024).Move(0, .16, .010), Yard(.48, .014).Repaint(Gold).Move(0, .625, .030), Sail(.45, .310, .095, Tint).Move(0, .310, .040), Stitched(.45, .310, .095, [(-.70, .84), (-.34, .66), (.02, .80), (.40, .64), (.70, .84), (.22, .36), (-.18, .32), (-.50, .18)], [(0, 1), (1, 2), (2, 3), (3, 4), (3, 5), (5, 6), (6, 7), (1, 6)], .027).Move(0, .310, .040));
    m.Add(Pole(.38, .018).Move(0, .17, .230), Yard(.30, .011).Repaint(Gold).Move(0, .515, .245), Sail(.27, .210, .058, Violet).Move(0, .302, .251), Plate(Crescent(.070, .062, .036, .004), .010, GlowPearl, .002).Move(-.030, .118, 0).OnSail(.27, .210, .058).Move(0, .302, .251));
    return m;
  }

  private static Mesh Dinghy() {
    // The Little Dipper. Seven stars, one passenger, no complaints so far.
    var m = Lathe(14, Gold, .006, (.060, -.070), (.110, -.050), (.142, .010), (.146, .056, Tint), (.156, .078, Tint), (.130, .080, Tint.Shade), (.120, .020, Gold.Shade), (0, .004)).Scale(1, 1, 1.10);
    V3[] handle = [(.066, .066, -.134), (.102, .120, -.222), (.092, .190, -.276), (.060, .270, -.300)];
    m.Add(Tube([(.040, .050, -.110), .. handle], [.017, .016, .014, .013, .012], Gold, 7));
    V3[] stars = [(-.110, .084, .104), (.112, .084, .096), (.096, .084, -.110), handle[1] + new V3(0, .016, 0), handle[2] + new V3(0, .014, 0), handle[3] + new V3(0, .018, 0), (-.100, .084, -.116)];
    foreach (var (at, i) in stars.Select((at, i) => (at, i))) m.Add(Spark(i == 5 ? .046 : .034, .014).Move(at + new V3(0, .010, 0)));
    foreach (var s in _sides) m.Add(Sign([(s * .118, -.010, .090), (s * .146, .026, .000), (s * .118, -.010, -.090)], [(0, 1), (1, 2)], .021, new V3(0, 0, 0)));
    m.Add(Block(.220, .018, .050, Birch, .005).Move(0, .074, .070));
    m.Add(Lathe(14, Navy.Shade, .007, (.140, .06, Tint), (.142, .095, Navy.Shade), (.122, .200), (.112, .292), (.088, .356), (.05, .392)).Front(Tint, 18, .09, .36).Add(Torus(.084, .029, Tint, 14, 6).Scale(1, .85, 1).Lift(.374), Eclipse(Navy.Shade)).Lift(-.04).Scale(.68).Move(0, .020, -.020));
    foreach (var s in _sides) m.Add(Hand((s * .072, .188, -.004), (s * .112, .134, .066), .026, Navy.Shade), Tube((s * .072, .146, .052), (s * .286, -.020, .124), .0085, Birch, 5), Plate(Crescent(.044, .040, .018, .004), .012, GlowPearl, .002).Roll(s < 0 ? 220 : -40).Move(s * .290, -.030, .126));
    return m;
  }

  private static Mesh Pirate() {
    // The new moon. It's there. One only never sees it in time.
    var m = Boat(.60, .150, .110, Ink, Tint, .14, .14);
    m.Add(Tube(Curve(4, (0, .230, .270), (0, .330, .330), (0, .420, .280)), [.020, .019, .018, .017, .015, .013, .010, .006, .002], Ink.Light, 7), Mesh.Of(Lathe(16, Ink.Shade, .003, (.044, -.010), (.044, .010)).Tip(90), Torus(.046, .0045, GlowPearl, 20, 5).Tip(90)).Move(0, .420, .300));
    foreach (var s in _sides) m.Add(Sign([(s * .124, .040, .130), (s * .150, .058, .020), (s * .146, .034, -.090), (s * .118, .058, -.190)], [(0, 1), (1, 2), (2, 3)], .015, new V3(0, .04, 0)));
    m.Add(Pole(.58, .017).Move(0, .09, -.120), Yard(.38).Repaint(Ink.Light).Move(0, .610, -.106), Sail(.36, .330, .075, Ink).Move(0, .275, -.100));
    m.Add(Mesh.Of(Lathe(24, Ink.Shade, 0, (.082, -.006), (.082, .004)).Tip(90).Move(0, .177, 0), Torus(.084, .0065, GlowPearl, 26, 5).Tip(90).Move(0, .177, .002), Spark(.052, .010).Move(.060, .237, .005)).OnSail(.36, .330, .075).Move(0, .275, -.100));
    foreach (var x in (double[])[-.13, -.055, .035, .115]) m.Add(Hull(Ink, .003, (x - .034, .280, -.076), (x + .034, .280, -.076), (x, .215, -.082), (x - .03, .285, -.090), (x + .03, .285, -.090)));
    m.Add(Lathe(14, Navy.Shade, .007, (.140, .06, Tint), (.142, .095, Navy.Shade), (.122, .200), (.112, .292), (.088, .356), (.05, .392)).Front(Tint, 18, .09, .36).Add(Torus(.084, .029, Tint, 14, 6).Scale(1, .85, 1).Lift(.374), Eclipse(Navy.Shade)).Lift(-.04).Scale(.64).Move(0, .092, .116));
    return m.Add(Pennant(.17, .085).Move(.006, .690, -.120));
  }

  private static Mesh Explorer() {
    // On foot, for once. Looks up all the time, and has walked into every tree on the way.
    var m = Mesh.Of(Lathe(14, Violet, .007, (.120, .050, Violet.Shade), (.126, .076, Violet), (.098, .196, Gold), (.101, .220, Violet), (.111, .302), (.084, .366), (.05, .392)), Collar(Tint, .072), Hand((-.100, .330, 0), (-.178, .235, .120), .034), Hand((.100, .330, 0), (.130, .330, .130), .034));
    foreach (var s in _sides) m.Add(Hull(Walnut, .008, (s * .025, 0, -.040), (s * .095, 0, -.040), (s * .025, 0, .100), (s * .095, 0, .090), (s * .030, .065, -.035), (s * .090, .065, -.035), (s * .032, .034, .085), (s * .088, .034, .078)));
    m.Add(Staff(.60, .225).Tip(-6).Roll(6).Move(-.182, .240, .124), Spark(.052, .016).Move(-.222, .618, .084));
    m.Add(Box(.176, .180, .105, Mud, .014).Move(0, .150, -.130), Box(.186, .046, .115, Tint, .010).Move(0, .296, -.130), Block(.030, .064, .014, Gold, .003).Move(0, .288, -.189));
    foreach (var (x, h, roll) in ((double, double, double)[])[(-.050, .230, 8), (.004, .260, -4), (.052, .214, -14)]) m.Add(Lathe(8, Cream, .003, (.019, 0, Cream), (.019, h * .46, Tint), (.021, h * .54, Cream), (.019, h)).Roll(roll).Move(x, .310, -.130));
    // Brass, three parts, borrowed from the observatory for one night.
    m.Add(Lathe(10, Brass, .004, (.018, 0, Brass), (.018, .070, Walnut), (.025, .074, Walnut), (.025, .150, Brass), (.033, .154, Brass), (.033, .226, Gold), (.036, .234, GlowPearl), (0, .234)).Tip(52).Move(.128, .356, .060));
    return m;
  }

  public override IEnumerable<Figure> Cast() => [
    new("warrior", Warrior(), _neck), new("archer", Archer(), _neck), new("defender", Defender(), _neck), new("swordsman", Swordsman(), (0, .392, 0)), new("mind_bender", MindBender(), (0, .392, 0)), new("cloak", Cloak()), new("dagger", Twins()),
    new("rider", Rider(), (0, .520, -.035), .92), new("knight", Knight(), (0, .571, -.045), .88), new("catapult", Catapult()), new("polytaur", Polytaur(), (0, .518, .118), .86),
    new("dragon_egg", DragonEgg()), new("baby_dragon", BabyDragon()), new("fire_dragon", FireDragon()),
    new("raft", Raft(), (0, .346, .060), .80), new("scout", Scout(), (0, .314, .070), .64), new("rammer", Rammer(), (0, .326, .130), .66), new("bomber", Bomber(), (.088, .352, -.105), .68), new("juggernaut", Juggernaut()), new("dinghy", Dinghy()), new("pirate", Pirate()),
    new("explorer", Explorer(), _neck) { Look = (-16, 0, 0) },
  ];

  // Where one can see them best ------------------------------------------------------------------------------------------------------------

  public override Mesh Hall() {
    var m = Mesh.Of(Lathe(8, Violet.Shade, .008, (.206, 0), (.206, .026)).Smooth(false).Turn(22.5), Lathe(8, Cream, .008, (.184, .024), (.184, .052)).Smooth(false).Turn(22.5), Observatory(.128, .190).Turn(45).Move(-.020, .050, -.020));
    foreach (var (x, z, r, h) in ((double, double, double, double)[])[(.128, -.110, .048, .170), (-.110, .128, .048, .130)]) m.Add(Observatory(r, h).Turn(45).Move(x, .050, z));
    m.Add(Cities.Arch(.060, .112, GlowWindow, Gold).Move(0, .050, .110).Turn(12), Cities.Arch(.060, .112, GlowWindow, Gold).Move(0, .050, .110).Turn(78));
    // A needle of gold that says what time it is, if the sun would only come up.
    m.Add(Lathe(8, Gold, .003, (.030, .050), (.024, .064), (.008, .072), (.006, .200)).Move(.128, 0, .128), Torus(.034, .0045, Gold, 16, 5).Tip(66).Turn(45).Move(.128, .214, .128), Torus(.034, .0045, Gold, 16, 5).Tip(20).Turn(45).Move(.128, .214, .128), Rock(.014, .014, .014, 14, 3, GlowPearl, .001).Move(.128, .214, .128));
    foreach (var (a, y) in ((double, double)[])[(100, .150), (150, .110), (200, .160), (-60, .130), (-105, .170)]) m.Add(Spark(.022, .006).Turn(a).Move(Around(a, .050 + y, .130) + new V3(-.020, 0, -.020)));
    return m;
  }

  public override Mesh House() {
    var m = Mesh.Of(Lathe(8, Violet.Shade, .006, (.120, 0), (.120, .018)).Smooth(false).Turn(22.5), Observatory(.092, .124).Turn(45).Lift(.014));
    m.Add(Cities.Arch(.038, .072, Violet, Gold).Move(0, .018, .088), Cities.Pane(.028, .034, GlowWindow, Gold).Turn(90).Move(.090, .078, 0));
    return m.Add(Plate(Crescent(.030, .026, .014, .002), .010, GlowPearl, .002).Turn(45).Move(-.004, .262, -.004));
  }
}
