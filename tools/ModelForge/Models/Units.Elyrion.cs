using ModelForge.Kit;
using static ModelForge.Kit.Paints;
using static ModelForge.Kit.Shapes;
using static ModelForge.Models.Parts;

namespace ModelForge.Models;

public static partial class Units {
  /// <summary>Creatures of the enchanted forest: the polytaur and the dragon, from the egg to its full size.</summary>
  private static IEnumerable<Model> Elyrion() {
    yield return Unit("polytaur", Polytaur(), (0, .518, .118), .86);
    yield return Unit("dragon_egg", DragonEgg());
    yield return Unit("baby_dragon", BabyDragon());
    yield return Unit("fire_dragon", FireDragon());
  }

  /// <summary>What flying pieces rest on: a small stand and a slim peg that holds them up in the air.</summary>
  internal static Mesh FlightStand(double height, double r = .150) => Mesh.Of(
    Stand(r), Lathe(10, Base, .004, (.034, .040), (.020, .062)), Lathe(8, Birch, 0, (.0115, .055), (.0095, height)));

  private static Mesh Polytaur() {
    var m = Mesh.Of(LongStand(.205, .320),
      // Body of a stag: a deep chest, a back that sinks a little and strong hips.
      Hull(Lilac, .018,
        (-.060, .190, -.265), (.060, .190, -.265), (-.082, .290, -.240), (.082, .290, -.240), (-.044, .338, -.200), (.044, .338, -.200),
        (-.078, .172, -.090), (.078, .172, -.090), (-.060, .312, -.060), (.060, .312, -.060), (-.090, .240, -.150), (.090, .240, -.150),
        (-.080, .176, .120), (.080, .176, .120), (-.090, .280, .120), (.090, .280, .120), (-.052, .340, .110), (.052, .340, .110), (0, .220, .180), (-.040, .290, .176), (.040, .290, .176)),
      Hull(Snow, .010, (-.052, .164, -.190), (.052, .164, -.190), (-.058, .160, .110), (.058, .160, .110), (-.070, .190, -.180), (.070, .190, -.180), (-.076, .192, .112), (.076, .192, .112), (0, .196, .186)),
      Lathe(9, Snow, .005, (.028, 0), (.048, .036), (.034, .096), (.004, .140)).Tip(-126).Move(0, .312, -.236));
    foreach (var s in (int[])[-1, 1]) {
      // Hind legs with a proper hock, one front leg stamping and the other in the air.
      m.Add(Hull(Lilac, .012, (s * .022, .290, -.262), (s * .094, .280, -.250), (s * .024, .290, -.130), (s * .092, .280, -.140), (s * .036, .150, -.250), (s * .080, .150, -.250), (s * .036, .150, -.196), (s * .080, .150, -.196)));
      m.Add(Tube([(s * .058, .178, -.226), (s * .060, .130, -.262), (s * .058, .068, -.232)], [.029, .022, .018], Lilac.Shade, 7), Box(.046, .036, .056, Violet, .008, .036, .042).Move(s * .058, .040, -.226));
      if (s < 0) {
        m.Add(Tube([(s * .062, .250, .130), (s * .068, .196, .222), (s * .064, .128, .188)], [.038, .027, .019], Lilac.Shade, 7), Box(.044, .036, .050, Violet, .008, .034, .040).Tip(26).Move(s * .064, .097, .172));
      }
      else {
        m.Add(Tube([(s * .060, .250, .118), (s * .064, .160, .136), (s * .060, .068, .122)], [.038, .025, .019], Lilac.Shade, 7), Box(.046, .036, .056, Violet, .008, .036, .042).Move(s * .060, .040, .128));
      }
      // Stars on the flanks.
      foreach (var (y, z, r) in ((double, double, double)[])[(.262, -.200, .017), (.292, -.140, .011), (.236, -.112, .014), (.276, -.060, .015), (.226, -.030, .010), (.262, .030, .012)]) m.Add(Ball(r, GlowSpirit, 7, 5).Scale(.5, 1, 1).Move(s * (.084 - (Math.Abs(z + .09) * .02)), y, z));
    }
    // The shirt grows out of the shoulders, over a cloth thrown across the back.
    m.Add(Lathe(12, Tint, .006, (.074, .300, Gold), (.072, .322, Tint), (.084, .418), (.062, .484), (.042, .516)).Move(0, 0, .118), Torus(.054, .012, Gold, 12, 5).Move(0, .502, .118));
    m.Add(Hull(Tint, .010, (-.094, .214, -.110), (.094, .214, -.110), (-.096, .214, .070), (.096, .214, .070), (-.074, .322, -.110), (.074, .322, -.110), (-.074, .346, .070), (.074, .346, .070), (-.050, .334, -.110), (.050, .334, -.110), (-.050, .356, .060), (.050, .356, .060)).Repaint((c, _, p) => c.Y < .228 ? Gold with { Step = p.Step } : p));
    m.Add(Arm((-.074, .452, .120), (-.170, .384, .196), SkinElf, .030), Arm((.074, .452, .120), (.156, .366, .180), SkinElf, .030));
    // Moon glaive.
    m.Add(Mesh.Of(Staff(.68, .34), Torus(.018, .008, Gold, 8, 5).Lift(.315), Moonblade(.150).Lift(.420)).Tip(-2).Roll(9).Move(-.172, .384, .198));
    // Leaf shield.
    m.Add(Mesh.Of(Plate([(0, -.106), (.058, -.050), (.072, .026), (.039, .088), (0, .118), (-.039, .088), (-.072, .026), (-.058, -.050)], .024, Mint, .008), Plate([(0, -.080), (.040, -.036), (.049, .022), (.026, .064), (0, .088), (-.026, .064), (-.049, .022), (-.040, -.036)], .034, Tint, .006).Move(0, 0, .003), Block(.010, .176, .042, Mint.Light, .003)).Turn(30).Move(.172, .366, .212));
    return m;
  }

  /// <summary>Crescent blade with its horns up and a light caught in between. Origin at its middle.</summary>
  internal static Mesh Moonblade(double r) {
    var edge = new List<(double, double)>();
    for (var i = 0; i <= 10; i++) edge.Add((Math.Sin((-128 + (i * 25.6)) * Math.PI / 180) * r * .62, -Math.Cos((-128 + (i * 25.6)) * Math.PI / 180) * r * .62));
    for (var i = 10; i >= 0; i--) edge.Add((Math.Sin((-112 + (i * 22.4)) * Math.PI / 180) * r * .46, (r * .13) - (Math.Cos((-112 + (i * 22.4)) * Math.PI / 180) * r * .44)));
    return Mesh.Of(Plate([.. edge], .024, Steel, .007), Rock(r * .20, r * .24, r * .16, 14, 6, GlowSpirit, .003).Lift(r * .16), Block(.034, .040, .032, Gold, .006).Lift(-r * .60));
  }

  private static Mesh DragonEgg() {
    var m = Mesh.Of(Stand(.235), Lathe(12, Straw, .006, (.130, .040), (.190, .078, Straw), (.165, .118), (.120, .122)));
    // Nest of branches thrown together.
    var dice = new Dice(14);
    for (var i = 0; i < 34; i++) {
      double a = (i * Math.Tau / 34) + dice.Jitter(.12), y = .060 + (i % 4 * .024), r = .176 + dice.Jitter(.010) + (i % 4 * .003);
      V3 middle = (Math.Sin(a) * r, y, Math.Cos(a) * r), along = new V3(Math.Cos(a), dice.Range(-.12, .30), -Math.Sin(a)) * dice.Range(.066, .100);
      m.Add(Tube(middle - along, middle + along, .0125, i % 4 == 0 ? Birch : i % 4 == 2 ? Walnut : Oak, 5, .008));
    }
    foreach (var (a, t) in ((double, double)[])[(38, 20), (150, 16), (-62, 24), (-160, 18)]) m.Add(Frond(.100, .056, Mint, 160, .010).Tip(t + 40).Turn(a).Move(Math.Sin(a * Math.PI / 180) * .176, .130, Math.Cos(a * Math.PI / 180) * .176));
    // The egg, covered with rows of scales that overlap downwards like the tiles of a roof.
    const double BOTTOM = .066;
    const double H = .430;
    double Girth(double t) => .158 * Math.Sin(Math.PI * Math.Pow(Math.Clamp(t, 0, 1), .76)) * (1.07 - (.20 * t));
    m.Add(Lathe(18, Tint, 0, [.. Enumerable.Range(0, 15).Select(i => new Ring(Math.Max(0, Girth(i / 14.0)), BOTTOM + (H * i / 14), i > 12 ? Tint.Light : Tint))]));
    for (var row = 0; row < 7; row++) {
      double top = .92 - (row * .106), tip = top - .160;
      double high = Girth(top), low = Girth(tip), middle = Girth((top + tip) / 2), count = Math.Max(5, Math.Round(middle * 58));
      for (var i = 0; i < count; i++) {
        double w = middle * Math.Tan(Math.PI / count) * 1.02, y = BOTTOM + (H * tip), rise = H * (top - tip);
        m.Add(Hull(row % 2 == 0 ? Tint.Light : Tint, 0, (-w * .62, y + rise, high - .004), (w * .62, y + rise, high - .004), (-w, y + (rise * .52), middle + .003), (w, y + (rise * .52), middle + .003), (-w * .56, y + (rise * .12), low + .010), (w * .56, y + (rise * .12), low + .010), (0, y, low + .010),
          (0, y + (rise * .55), middle + .011), (-w * .8, y + (rise * .5), middle - .016), (w * .8, y + (rise * .5), middle - .016)).Repaint((_, n, q) => n.Y < -.30 ? q.Edge : q).Turn((i + (row % 2 * .5)) * 360 / count));
      }
    }
    // Something is glowing inside, and about to come out.
    (double X, double Y)[] crack = [(-.078, .058), (-.038, .016), (-.056, -.012), (-.008, -.040), (.012, -.002), (.044, -.034), (.086, .012)];
    V3 On((double X, double Y) p) {
      var girth = Girth((.300 + p.Y - BOTTOM) / H) + .012;
      return (p.X, .300 + p.Y, Math.Sqrt(Math.Max(0, (girth * girth) - (p.X * p.X))));
    }
    for (var i = 0; i + 1 < crack.Length; i++) m.Add(Tube(On(crack[i]), On(crack[i + 1]), i == 0 ? .004 : .010, GlowFire, 5, i == crack.Length - 2 ? .004 : .010));
    m.Add(Tube(On(crack[3]), On((-.014, -.082)), .009, GlowFire, 5, .003), Tube(On(crack[4]), On((.020, .044)), .009, GlowFire, 5, .003));
    return m;
  }

  /// <summary>
  /// Wing of a dragon spreading towards +X from its root at the origin: three fingers, and a skin that hangs in
  /// arches between them.
  /// </summary>
  internal static Mesh DragonWing(double span, Paint skin, Paint bone, double thick = .012) {
    V3 wrist = (span * .34, span * .40, 0), tip = (span, span * .30, 0), second = (span * .80, -span * .10, 0), third = (span * .46, -span * .24, 0);
    var m = Mesh.Of(Plate([
      (0, .010), (wrist.X, wrist.Y), (span * .70, span * .42), (tip.X, tip.Y), (span * .84, span * .08), (second.X, second.Y), (span * .60, span * .00), (third.X, third.Y), (span * .24, -span * .06), (span * .06, -span * .20), (-span * .02, -span * .08),
    ], thick, skin, thick * .3));
    m.Add(Tube([(0, 0, 0), wrist], [span * .046, span * .034], bone, 7), Ball(span * .044, bone, 8, 5).Move(wrist));
    foreach (var finger in (V3[])[tip, second, third]) m.Add(Tube([wrist, V3.Lerp(wrist, finger, .5) + new V3(0, span * .030, 0), finger], [span * .028, Math.Max(span * .022, thick * .63), Math.Max(span * .008, thick * .63)], bone, 6));
    return m.Add(Cone(span * .026, span * .100, Cream, 6).Aim((.2, 1, .35)).Move(wrist));
  }

  private static Mesh BabyDragon() {
    var m = Mesh.Of(FlightStand(.340),
      // Round tummy, small neck, big head.
      Lathe(14, Lilac, 0, (.030, .275), (.086, .305), (.112, .368), (.100, .432), (.068, .486), (.046, .512)).Tip(8).Move(0, 0, -.055),
      Ball(.094, Cream, 14, 9).Scale(.82, 1.02, .72).Tip(6).Move(0, .376, .058),
      Ball(.128, Lilac, 16, 11).Scale(1.04, .94, 1).Move(0, .590, .030),
      Hull(Lilac, .016, (-.070, .560, .100), (.070, .560, .100), (-.064, .618, .110), (.064, .618, .110), (-.052, .548, .182), (.052, .548, .182), (-.044, .594, .186), (.044, .594, .186)),
      Hull(Cream, .008, (-.056, .538, .095), (.056, .538, .095), (-.046, .530, .178), (.046, .530, .178), (-.060, .554, .100), (.060, .554, .100), (-.050, .550, .184), (.050, .550, .184)));
    foreach (var s in (int[])[-1, 1]) {
      m.Add(Ball(.026, Ink, 10, 7).Scale(1, 1.45, .5).Tip(-14).Turn(s * 26).Move(s * .058, .632, .134), Ball(.0085, Snow.Edge, 6, 4).Move((s * .058) + .010, .652, .146));
      m.Add(Ball(.008, Ink, 6, 4).Move(s * .020, .584, .188), Ball(.019, Rose, 8, 5).Scale(1, .7, .3).Turn(s * 50).Move(s * .096, .586, .112));
      // Horns, ear fins, paws and dangling feet.
      m.Add(Tube(Curve(3, (s * .044, .692, -.010), (s * .066, .748, -.040), (s * .060, .790, -.088)), Taper(7, .020, .015, .003), Cream, 7));
      m.Add(Plate([(0, -.024), (.070, .004), (.108, .052), (.058, .050), (.040, .078), (0, .034)], .014, Tint, .005).Scale(s, 1, 1).Turn(s * 24).Move(s * .114, .612, -.020));
      m.Add(Tube([(s * .076, .418, .008), (s * .110, .384, .060), (s * .086, .374, .104)], [.026, .023, .021], Lilac.Shade, 7), Ball(.024, Lilac, 8, 5).Move(s * .084, .374, .110));
      m.Add(Ball(.044, Lilac, 10, 7).Scale(.9, 1, 1.1).Move(s * .066, .318, .000), Hull(Lilac.Shade, .007, (s * .040, .262, -.010), (s * .092, .262, -.010), (s * .036, .262, .060), (s * .100, .262, .062), (s * .046, .304, -.004), (s * .086, .304, -.004)));
      for (var i = 0; i < 3; i++) m.Add(Cone(.009, .022, Cream, 5).Tip(90).Move(s * (.050 + (i * .018)), .270, .058));
      m.Add(DragonWing(.300, Tint, Violet).Scale(s, 1, 1).Turn(s * 16).Tip(-24).Move(s * .054, .470, -.066));
    }
    // Tail with a painted spade, and a row of soft spikes.
    var tail = Curve(4, (0, .330, -.110), (.020, .270, -.190), (.110, .238, -.230), (.180, .290, -.200));
    m.Add(Tube(tail, Taper(tail.Length, .062, .044, .028, .014), Lilac, 9), Plate([(-.014, 0), (.014, 0), (.050, .040), (0, .096), (-.050, .040)], .020, Tint, .006).Roll(-34).Move(.176, .284, -.200));
    foreach (var (y, z, k) in ((double, double, double)[])[(.702, -.038, 1), (.664, -.090, 1.1), (.505, -.080, 1), (.450, -.102, 1), (.375, -.150, .8)]) m.Add(Hull(Tint.Light, .003, (-.010 * k, y, z + (.026 * k)), (.010 * k, y, z + (.026 * k)), (-.010 * k, y - (.020 * k), z - (.014 * k)), (.010 * k, y - (.020 * k), z - (.014 * k)), (0, y + (.034 * k), z - (.030 * k))));
    return m;
  }

  private static Mesh FireDragon() {
    var neck = Curve(4, (0, .430, .060), (0, .520, .130), (0, .640, .120), (0, .720, .170));
    var tail = Curve(5, (0, .420, -.170), (.010, .340, -.290), (.090, .250, -.350), (.200, .250, -.310), (.262, .330, -.250));
    var m = Mesh.Of(
      // Chest and hips are one long carved barrel.
      Hull(Violet, .020, (-.070, .335, .080), (.070, .335, .080), (-.112, .420, .060), (.112, .420, .060), (-.076, .505, .040), (.076, .505, .040), (-.050, .400, .140), (.050, .400, .140), (0, .350, .130),
        (-.060, .350, -.170), (.060, .350, -.170), (-.082, .410, -.140), (.082, .410, -.140), (-.046, .478, -.150), (.046, .478, -.150), (0, .400, -.220)),
      Tube(neck, Taper(neck.Length, .092, .076, .060, .056), Violet, 11),
      Tube(tail, Taper(tail.Length, .076, .056, .040, .026, .012), Violet, 9),
      Plate([(-.016, 0), (.016, 0), (.072, .050), (0, .150), (-.072, .050)], .026, Tint, .008).Roll(-24).Tip(20).Move(.258, .318, -.254),
      // Head with a heavy brow, jaws open.
      Hull(Violet, .018, (-.068, .706, .120), (.068, .706, .120), (-.074, .772, .130), (.074, .772, .130), (-.044, .806, .150), (.044, .806, .150), (-.056, .706, .230), (.056, .706, .230), (-.052, .764, .250), (.052, .764, .250)),
      Hull(Violet, .012, (-.052, .706, .220), (.052, .706, .220), (-.050, .760, .230), (.050, .760, .230), (-.034, .704, .345), (.034, .704, .345), (-.030, .742, .345), (.030, .742, .345)),
      Hull(Violet.Shade, .010, (-.048, .676, .190), (.048, .676, .190), (-.044, .694, .200), (.044, .694, .200), (-.028, .620, .300), (.028, .620, .300), (-.026, .640, .310), (.026, .640, .310)),
      // Fire building up between the teeth.
      Rock(.036, .032, .058, 16, 8, GlowFire, .003).Move(0, .676, .270), Rock(.024, .020, .034, 12, 3, GlowLava, .002).Move(.008, .668, .330), Ball(.012, GlowFire, 6, 4).Move(-.014, .690, .372), Ball(.008, GlowLava, 6, 4).Move(.020, .706, .384));
    // Golden plates from the chin down to the chest.
    var girth = Taper(neck.Length, .092, .076, .060, .056);
    for (var i = 0; i + 2 < neck.Length; i++) {
      var step = neck[i + 1] - neck[i];
      var front = new V3(0, -step.Z, step.Y).Unit;
      m.Add(Block(girth[i] * 1.30, step.Length * 1.12, girth[i] * .60, i % 2 == 0 ? Gold : Gold.Light, .010).Tip(-Math.Atan2(front.Y, front.Z) * 180 / Math.PI).Move(V3.Lerp(neck[i], neck[i + 1], .5) + (front * girth[i] * .78)));
    }
    foreach (var s in (int[])[-1, 1]) {
      m.Add(Hull(GlowFire, .002, (s * .056, .752, .218), (s * .070, .766, .176), (s * .058, .776, .206), (s * .074, .748, .196)), Hull(Violet.Light, .006, (s * .040, .774, .232), (s * .078, .758, .218), (s * .050, .788, .160), (s * .086, .770, .150), (s * .066, .784, .190)));
      m.Add(Tube(Curve(4, (s * .050, .776, .142), (s * .092, .830, .076), (s * .096, .842, -.004), (s * .122, .880, -.062)), Taper(13, .025, .020, .013, .003), Cream, 8));
      m.Add(Hull(Tint, .005, (s * .068, .740, .130), (s * .074, .772, .130), (s * .066, .720, .150), (s * .160, .768, .052), (s * .130, .716, .078), (s * .070, .744, .110)));
      m.Add(Ball(.008, Ink, 6, 4).Move(s * .020, .746, .342));
      foreach (var (x, y, z) in ((double, double, double)[])[(.026, .708, .336), (.034, .708, .300), (.042, .708, .262)]) m.Add(Cone(.0085, .026, Snow, 4).Tip(180).Move(s * x, y, z));
      foreach (var (x, y, z) in ((double, double, double)[])[(.020, .636, .300), (.032, .656, .262)]) m.Add(Cone(.008, .024, Snow, 4).Move(s * x, y, z));
      // Legs tucked under the body, claws ready.
      m.Add(Ball(.066, Violet, 10, 7).Scale(.8, 1.1, 1.1).Move(s * .084, .372, -.110), Tube([(s * .090, .350, -.110), (s * .100, .284, -.070), (s * .092, .262, -.020)], [.040, .027, .024], Violet.Shade, 8));
      m.Add(Tube([(s * .092, .400, .080), (s * .128, .330, .110), (s * .096, .300, .170)], [.036, .026, .022], Violet.Shade, 8));
      foreach (var (x, y, z) in ((double, double, double)[])[(.092, .258, -.014), (.096, .296, .176)]) for (var i = -1; i <= 1; i++) m.Add(Cone(.011, .044, Cream, 5).Tip(104).Turn(i * 24).Move(s * (x + (i * .014)), y, z));
      m.Add(DragonWing(.440, Tint, Plum, .014).Roll(14).Scale(s, 1, 1).Turn(s * 16).Tip(-28).Move(s * .070, .494, -.040));
    }
    // Spikes from the head to the tail.
    foreach (var (y, z, k) in ((double, double, double)[])[(.790, .124, .8), (.752, .104, 1), (.680, .050, 1.1), (.594, .046, 1.2), (.520, -.020, 1.3), (.500, -.100, 1.2), (.462, -.190, 1.1), (.384, -.276, .9)]) m.Add(Hull(Tint.Light, .004, (-.012 * k, y, z + (.030 * k)), (.012 * k, y, z + (.030 * k)), (-.012 * k, y - (.030 * k), z - (.020 * k)), (.012 * k, y - (.030 * k), z - (.020 * k)), (0, y + (.044 * k), z - (.044 * k))));
    // The biggest thing in the sky: scaled up around the peg that holds it.
    return FlightStand(.390, .215).Add(m.Scale(1.15).Lift(-.020));
  }
}
