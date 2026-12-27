using ModelForge.Kit;
using static ModelForge.Kit.Paints;
using static ModelForge.Kit.Shapes;
using static ModelForge.Models.Parts;

namespace ModelForge.Models;

/// <summary>
/// Every troop as a painted figurine facing +Z, right hand on -X. Land pieces stand at y = 0, ships float with
/// the waterline at y = 0. Pieces with a "head" socket wear the head of the tribe that trained them.
/// </summary>
public static partial class Units {
  public static IEnumerable<Model> All() => [.. Infantry(), .. Mounted(), .. Naval(), .. Special(), .. Aquarion(), .. Elyrion(), .. Cymanti()];

  /// <summary>Who swims leaves a wake instead, and who flies doesn't get wet.</summary>
  private static readonly string[] _keepsOut = [
    "raft", "scout", "rammer", "bomber", "juggernaut", "dinghy", "pirate", "raychi", "shark", "jelly", "puffer", "living_island", "phychi", "moth", "baby_dragon", "fire_dragon", "explorer", "tail", "link",
  ];

  internal static bool Wades(string name) => !_keepsOut.Contains(name);

  private static Model Unit(string name, Mesh mesh, V3? head = null, double headScale = 1, V3 look = default) {
    var model = new Model("units/" + name, mesh) { Reach = .26, Wades = Wades(name) };
    return head is { } at ? model.Socket("head", at, headScale, look) : model;
  }

  private static readonly V3 _neck = (0, .384, 0);

  private static IEnumerable<Model> Infantry() {
    yield return Unit("warrior", Warrior(), _neck);
    yield return Unit("archer", Archer(), _neck);
    yield return Unit("defender", Defender(), _neck);
    yield return Unit("swordsman", Swordsman(), (0, .392, 0));
    yield return Unit("mind_bender", MindBender(), (0, .392, 0));
    yield return Unit("cloak", Cloak());
    yield return Unit("dagger", DaggerThief());
    yield return Unit("giant", Giant(), (0, .575, .02), 1.42);
    yield return Unit("explorer", Explorer(), _neck);
  }

  /// <summary>Belongs to no army and stands on no base: boots, a stick, and a bag bigger than its back.</summary>
  private static Mesh Explorer() {
    var m = Mesh.Of(Torso(Sand, Walnut, .94), Collar(Tint, .072), Arm((-.100, .330, 0), (-.178, .235, .120), Sand.Shade, .034), Arm((.100, .330, 0), (.150, .300, .125), Sand.Shade, .034),
      Staff(.60, .225).Tip(-6).Roll(6).Move(-.182, .240, .124), Ball(.024, Brass, 8, 6).Move(-.221, .612, .084));
    foreach (var s in (int[])[-1, 1]) m.Add(Hull(Walnut, .008, (s * .025, 0, -.040), (s * .095, 0, -.040), (s * .025, 0, .100), (s * .095, 0, .090), (s * .030, .055, -.035), (s * .090, .055, -.035), (s * .032, .034, .085), (s * .088, .034, .078)));
    // The bag, with a rolled blanket on top and a pan that never stops ringing.
    m.Add(Box(.176, .190, .105, Mud, .014).Move(0, .165, -.125), Box(.186, .050, .115, Mud.Light, .010).Move(0, .300, -.125), Block(.030, .070, .014, Brass, .003).Move(0, .290, -.184),
      Lathe(10, Tint, .006, (.038, -.115, Cream), (.040, -.075, Tint), (.040, .075, Cream), (.038, .115)).Roll(90).Move(0, .388, -.125),
      Lathe(12, Iron, .004, (.050, 0), (.054, .016)).Roll(90).Move(.105, .215, -.120), Block(.010, .070, .016, Iron, .002).Move(.103, .285, -.120));
    // A spyglass, always at hand.
    return m.Add(Lathe(10, Brass, .004, (.018, 0, Brass), (.018, .050, Walnut), (.024, .054, Brass), (.024, .110)).Tip(74).Move(.150, .305, .105));
  }

  internal static Mesh Collar(Paint paint, double r = .068, double y = .374) => Torus(r, .0135, paint, 14, 5).Lift(y);

  private static Mesh Warrior() => Mesh.Of(
    Stand(), Torso(Tint, Walnut), Collar(Cream),
    Arm((-.105, .330, 0), (-.186, .226, .100), Tint.Shade), Arm((.105, .330, 0), (.165, .228, .115), Tint.Shade),
    Sword().Tip(-4).Roll(13).Move(-.190, .228, .108),
    Buckler().Turn(18).Move(.182, .236, .143),
    Block(.036, .030, .016, Brass, .005).Move(0, .211, .104));

  internal static Mesh Quiver(Paint tip) {
    var m = Mesh.Of(Lathe(9, Mud, .006, (.036, 0, Mud), (.044, .17, Brass), (.044, .186, Mud)));
    foreach (var (x, z, h) in ((double, double, double)[])[(-.014, .010, .235), (.016, .006, .250), (.0, -.014, .226)]) {
      m.Add(Peg(.0055, .10, Birch, 0, 5).Move(x, h - .10, z));
      m.Add(Plate([(-.017, 0), (.017, 0), (.017, .044), (0, .060), (-.017, .044)], .007, tip, .002).Turn(35 + (x * 2000)).Move(x, h - .045, z));
    }
    return m;
  }

  private static Mesh Archer() => Mesh.Of(
    Stand(), Torso(Tint, Mud, .96), Collar(Mud, .074),
    // Leather vest strap across the chest.
    Hull(Mud, .005, (-.080, .335, .068), (-.050, .350, .072), (.090, .215, .070), (.062, .198, .082), (-.076, .325, .092), (-.048, .340, .094), (.080, .215, .100), (.056, .200, .108)),
    Arm((-.100, .330, 0), (-.150, .215, .105), Tint.Shade, .033), Arm((.100, .330, 0), (.196, .275, .125), Tint.Shade, .033),
    Bow(.46).Turn(72).Move(.186, .275, .118),
    Arrow().Tip(62).Turn(-18).Move(-.148, .215, .060),
    Quiver(Cream).Roll(-22).Tip(-10).Move(-.030, .200, -.125));

  private static Mesh Defender() => Mesh.Of(
    Stand(), Torso(Tint, Iron, 1.10), Collar(Iron, .074, .372),
    Lathe(14, Iron, .007, (.118, .250), (.132, .300), (.098, .364), (.058, .378)),
    Dome(.056, Iron, 10, 3).Roll(62).Move(-.098, .318, 0), Dome(.056, Iron, 10, 3).Roll(-62).Move(.098, .318, 0),
    Arm((-.112, .320, 0), (-.196, .235, .075), Tint.Shade, .038), Arm((.112, .320, 0), (.120, .235, .143), Tint.Shade, .038),
    Spear(.615, .195).Tip(-3).Roll(4).Move(-.200, .235, .080),
    TowerShield().Scale(1.08).Turn(14).Tip(-5).Move(.088, .245, .194));

  internal static Mesh Cape(Paint paint, double top = .355, double hem = .065, double flare = .175) => Hull(paint, .012,
    (-.088, top, -.052), (.088, top, -.052), (-.074, top + .010, -.100), (.074, top + .010, -.100),
    (-flare, hem, -.092), (flare, hem, -.092), (-flare * .86, hem, -.158), (flare * .86, hem, -.158),
    (-.128, .22, -.128), (.128, .22, -.128));

  private static Mesh Swordsman() => Mesh.Of(
    Stand(), Torso(Steel, Walnut, 1.06).Front(Tint, 45, .05, .19).Front(Tint, 45, .23, .34),
    Plate(Star(4, .036, .013), .018, Cream, .004).Tip(-6).Move(0, .275, .124),
    Cape(Tint.Shade), Collar(Brass, .076, .374),
    Dome(.066, Tint, 12, 3, .92).Roll(56).Move(-.102, .312, 0), Dome(.066, Tint, 12, 3, .92).Roll(-56).Move(.102, .312, 0),
    Torus(.064, .0085, Brass, 12, 5).Roll(56).Move(-.102, .312, 0), Torus(.064, .0085, Brass, 12, 5).Roll(-56).Move(.102, .312, 0),
    Arm((-.115, .310, .01), (-.172, .240, .125), Steel, .036), Arm((.115, .310, .01), (.150, .205, .105), Steel, .036),
    Sword(.44, .076).Tip(-6).Roll(17).Move(-.176, .238, .132));

  private static Mesh MindBender() {
    var m = Mesh.Of(Stand(),
      Lathe(14, Tint, .007, (.146, .04, Gold), (.150, .066, Tint), (.112, .200), (.100, .290), (.082, .362), (.05, .392)).Front(Cream, 20, .07, .36),
      Collar(Gold, .070, .376));
    foreach (var s in (int[])[-1, 1]) {
      V3 shoulder = (s * .098, .328, 0), hand = s < 0 ? (-.196, .262, .085) : new V3(.200, .310, .100);
      m.Add(Tube([shoulder, V3.Lerp(shoulder, hand, .45) + new V3(0, .004, 0), V3.Lerp(shoulder, hand, .92)], [.036, .042, .062], Tint.Shade, 9));
      m.Add(Hand(hand, .034));
    }
    m.Add(Staff(.62, .22).Move(-.202, .262, .092));
    // Crescent holding a crystal.
    var moon = new List<(double, double)>();
    for (var i = 0; i <= 8; i++) moon.Add((Math.Sin((-150 + (i * 37.5)) * Math.PI / 180) * .062, -Math.Cos((-150 + (i * 37.5)) * Math.PI / 180) * .062));
    for (var i = 8; i >= 0; i--) moon.Add((Math.Sin((-140 + (i * 35)) * Math.PI / 180) * .040, .010 - (Math.Cos((-140 + (i * 35)) * Math.PI / 180) * .040)));
    m.Add(Plate([.. moon], .024, Gold, .006).Move(-.202, .705, .092));
    m.Add(Hull(GlowMagic, .004, (0, .038, 0), (.022, 0, .010), (-.022, 0, .010), (0, 0, -.022), (0, -.034, 0)).Move(-.202, .712, .092));
    // The spell floating over the open palm.
    m.Add(Rock(.044, .044, .044, 20, 7, GlowMagic, .004).Move(.206, .398, .112));
    m.Add(Torus(.070, .0065, Gold, 18, 5).Tip(24).Roll(14).Move(.206, .398, .112));
    return m;
  }

  /// <summary>Hooded shape without a face, only two eyes. Neck line at y = .36.</summary>
  internal static Mesh Hooded(Paint cloth) {
    var m = Mesh.Of(
      Lathe(14, cloth, .007, (.156, .04, Tint), (.158, .085, cloth), (.122, .200), (.112, .292), (.088, .356), (.05, .392)).Front(Tint, 20, .08, .36),
      Torus(.084, .029, Tint, 14, 6).Scale(1, .85, 1).Lift(.374),
      // Scarf tail.
      Plate([(0, 0), (.036, .004), (.052, -.15), (.030, -.128), (.008, -.16), (-.006, -.02)], .016, Tint, .005).Turn(150).Move(-.055, .372, -.075).Wind(p => Math.Clamp((.37 - p.Y) * 5, 0, 1)),
      Ball(.140, cloth, 14, 9).Scale(1, 1.02, 1).Move(0, .500, -.010),
      Tube(Curve(3, (0, .555, -.050), (0, .610, -.120), (0, .585, -.200)), [.108, .090, .072, .054, .036, .018, .001], cloth, 10),
      Ball(.106, Ink.Shade, 14, 8).Scale(1, 1.08, .62).Tip(-14).Move(0, .496, .072),
      Torus(.108, .021, cloth.Light, 16, 6).Scale(1, 1, 1.10).Tip(76).Move(0, .502, .078));
    foreach (var s in (int[])[-1, 1]) m.Add(Block(.036, .017, .014, GlowMagic, .003).Roll(s * -14).Tip(-18).Move(s * .038, .515, .137));
    return m;
  }

  private static Mesh Cloak() => Mesh.Of(
    Stand(), Hooded(Basalt),
    Arm((-.108, .300, .02), (-.182, .235, .120), Basalt.Shade, .034), Arm((.108, .300, .02), (.182, .235, .120), Basalt.Shade, .034),
    Dagger().Roll(180).Tip(24).Move(-.184, .236, .124), Dagger().Tip(18).Roll(-14).Move(.184, .236, .124));

  private static Mesh DaggerThief() {
    var m = Mesh.Of(Lathe(14, Ink, .007, (.116, .04, Mud), (.122, .070, Mud), (.094, .170, Tint), (.098, .204, Ink), (.104, .268), (.078, .326), (.05, .350)),
      Ball(.128, SkinTan, 16, 10).Move(0, .455, 0),
      Lathe(14, Tint, .006, (.030, -.012), (.110, .012), (.136, .070), (.132, .098)).Tip(-6).Move(0, .350, .004),
      Lathe(14, Tint, .006, (.133, .0), (.137, .028), (.110, .086), (.050, .118), (0, .126)).Tip(-20).Move(0, .486, -.016),
      Hull(Tint, .006, (-.03, .52, -.13), (.03, .52, -.13), (.055, .455, -.235), (.012, .43, -.215), (0, .47, -.14), (0, .50, -.20)));
    foreach (var s in (int[])[-1, 1]) {
      m.Add(Ball(.018, Ink, 9, 6).Scale(1, 1.45, .45).Tip(-10).Turn(s * 21).Move(s * .044, .478, .118));
      m.Add(Block(.050, .015, .018, Mud, .004).Roll(s * -16).Tip(-14).Move(s * .044, .512, .112));
      m.Add(Arm((s * .092, .282, 0), (s * .180, .205, .098), Ink, .031));
      m.Add(Dagger().Tip(34).Roll(s * -16).Move(s * .182, .206, .104));
    }
    return m.Add(Stand(.20));
  }

  private static Mesh Giant() {
    var m = Mesh.Of(Stand(.295),
      Lathe(14, Birch, .010, (.190, .04, Tint.Shade), (.204, .100, Tint), (.186, .222, Walnut), (.190, .272, Birch), (.214, .390), (.188, .505), (.120, .570), (.085, .592)),
      Lathe(8, Brass, .008, (.056, 0), (.056, .026)).Tip(90).Move(0, .247, .186),
      // Sash across the chest.
      Torus(.205, .024, Tint.Shade, 18, 6).Scale(1, 1.3, 1).Roll(-30).Lift(.405));
    foreach (var s in (int[])[-1, 1]) {
      m.Add(Dome(.112, Tint, 12, 4, .9).Roll(s * -48).Move(s * .172, .470, 0));
      m.Add(Torus(.108, .013, Brass, 14, 5).Roll(s * -48).Move(s * .172, .470, 0));
      m.Add(Box(.105, .070, .150, Walnut, .014).Move(s * .092, .040, .055));
    }
    m.Add(Tube(Curve(2, (-.205, .460, 0), (-.290, .350, .050), (-.262, .300, .150)), [.074, .068, .062, .060, .058], Birch, 10), Ball(.074, Birch, 10, 7).Move(-.262, .300, .165));
    m.Add(Tube(Curve(2, (.205, .460, 0), (.300, .335, .030), (.268, .235, .120)), [.074, .068, .062, .060, .058], Birch, 10), Ball(.074, Birch, 10, 7).Move(.266, .225, .130));
    m.Add(Lathe(10, Walnut, .006, (.071, 0), (.074, .070)).Aim((.35, -.65, .55)).Move(.294, .312, .060).Both());
    // Tree-trunk club resting on the shoulder.
    var club = Mesh.Of(Lathe(9, Oak, .012, (.034, -.09), (.040, .10), (.074, .38), (.090, .56), (.076, .62)), Lathe(9, Iron, .008, (.078, .385), (.084, .425)), Lathe(9, Iron, .008, (.092, .505), (.096, .545)));
    for (var i = 0; i < 5; i++) club.Add(Cone(.022, .052, Iron, 6).Aim((Math.Sin(i * 1.257), .1, Math.Cos(i * 1.257))).Move(Math.Sin(i * 1.257) * .076, .468, Math.Cos(i * 1.257) * .076));
    m.Add(club.Tip(-12).Roll(20).Move(-.262, .300, .165));
    return m;
  }

  // Mounted --------------------------------------------------------------------------------------------

  private static IEnumerable<Model> Mounted() {
    yield return Unit("rider", Rider(), (0, .520, -.035), .92);
    yield return Unit("knight", Knight(), (0, .535, -.045), .92);
    yield return Unit("catapult", Catapult());
  }

  /// <summary>Carved toy horse, hooves on the stand at y = .042.</summary>
  internal static Mesh Horse(Paint coat, Paint mane) {
    var m = Mesh.Of(
      Hull(coat, .016,
        (-.058, .150, -.150), (.058, .150, -.150), (-.066, .240, -.145), (.066, .240, -.145), (-.030, .272, -.120), (.030, .272, -.120),
        (-.072, .145, 0), (.072, .145, 0), (-.050, .262, 0), (.050, .262, 0),
        (-.060, .150, .125), (.060, .150, .125), (-.064, .245, .125), (.064, .245, .125), (-.030, .275, .110), (.030, .275, .110)),
      Hull(coat, .012, (-.044, .215, .070), (.044, .215, .070), (-.044, .200, .150), (.044, .200, .150), (-.028, .400, .118), (.028, .400, .118), (-.030, .345, .195), (.030, .345, .195)),
      Hull(coat, .011, (-.034, .430, .120), (.034, .430, .120), (-.034, .355, .150), (.034, .355, .150), (-.026, .330, .270), (.026, .330, .270), (-.024, .285, .262), (.024, .285, .262), (-.030, .420, .170), (.030, .420, .170)),
      Hull(mane, .007, (-.013, .445, .135), (.013, .445, .135), (-.013, .425, .085), (.013, .425, .085), (-.013, .265, .055), (.013, .265, .055), (-.013, .275, .095), (.013, .275, .095)),
      Hull(mane, .006, (-.016, .450, .150), (.016, .450, .150), (0, .405, .205), (0, .435, .200), (0, .43, .13)),
      Tube(Curve(3, (0, .250, -.145), (0, .235, -.205), (0, .120, -.222)), [.024, .030, .034, .034, .030, .022, .006], mane, 7),
      Hull(Ink, .003, (-.025, .318, .270), (.025, .318, .270), (-.023, .290, .264), (.023, .290, .264), (-.022, .300, .280), (.022, .300, .280)));
    foreach (var s in (int[])[-1, 1]) {
      m.Add(Hull(coat, .005, (s * .014, .425, .128), (s * .036, .425, .128), (s * .025, .425, .150), (s * .026, .478, .132)));
      m.Add(Ball(.012, Ink, 7, 5).Move(s * .034, .384, .182));
      foreach (var z in (double[])[-.112, .100]) {
        m.Add(Hull(coat, .008, (s * .022, .190, z - .032), (s * .064, .190, z - .030), (s * .022, .190, z + .032), (s * .064, .190, z + .030), (s * .030, .072, z - .017), (s * .058, .072, z - .017), (s * .030, .072, z + .015), (s * .058, .072, z + .015)));
        m.Add(Box(.036, .036, .042, mane, .006, .030, .034).Move(s * .044, .040, z));
      }
    }
    return m;
  }

  /// <summary>Peg rider sitting at the origin.</summary>
  internal static Mesh Seated(Paint cloth, Paint belt) {
    var m = Lathe(12, cloth, .006, (.082, 0, belt), (.084, .030, cloth), (.092, .140), (.070, .200), (.044, .226));
    foreach (var s in (int[])[-1, 1]) {
      m.Add(Tube([(s * .035, .022, 0), (s * .090, .004, .046), (s * .098, -.092, .036)], [.040, .038, .030], cloth.Shade, 8));
      m.Add(Box(.044, .036, .070, Walnut, .008).Move(s * .099, -.122, .046));
    }
    return m;
  }

  private static Mesh Rider() => Mesh.Of(
    LongStand(.195, .285), Horse(Oak, Cream),
    Hull(Tint, .010, (-.080, .170, -.105), (.080, .170, -.105), (-.080, .170, .050), (.080, .170, .050), (-.056, .278, -.105), (.056, .278, -.105), (-.056, .278, .050), (.056, .278, .050)),
    Seated(Tint, Walnut).Move(0, .285, -.035), Torus(.058, .012, Cream, 12, 5).Move(0, .500, -.035),
    Arm((-.080, .455, -.03), (-.165, .385, .055), Tint.Shade, .031), Arm((.080, .455, -.03), (.085, .385, .080), Tint.Shade, .031),
    Spear(.62, .30).Tip(13).Roll(6).Move(-.168, .385, .058),
    Tube(Curve(3, (.085, .385, .085), (.060, .350, .150), (.026, .318, .225)), [.005], Walnut, 4),
    Tube(Curve(3, (.085, .385, .085), (-.030, .370, .140), (-.026, .318, .225)), [.005], Walnut, 4));

  private static Mesh Knight() {
    var m = Mesh.Of(LongStand(.205, .300), Horse(Ink, Ink.Light),
      // Caparison: a carved cloth skirt with a cream hem.
      Hull(Cream, .008, (-.112, .062, -.172), (.112, .062, -.172), (-.108, .062, .160), (.108, .062, .160), (-.106, .090, -.168), (.106, .090, -.168), (-.103, .090, .156), (.103, .090, .156)),
      Hull(Tint, .010, (-.106, .088, -.168), (.106, .088, -.168), (-.103, .088, .156), (.103, .088, .156), (-.076, .262, -.156), (.076, .262, -.156), (-.072, .270, .140), (.072, .270, .140), (-.04, .290, -.12), (.04, .290, -.12), (-.04, .290, .11), (.04, .290, .11)),
      Hull(Tint, .010, (-.052, .230, .065), (.052, .230, .065), (-.054, .205, .160), (.054, .205, .160), (-.036, .398, .110), (.036, .398, .110), (-.038, .345, .200), (.038, .345, .200)),
      // Chanfron.
      Hull(Steel, .008, (-.036, .438, .145), (.036, .438, .145), (-.028, .345, .276), (.028, .345, .276), (-.034, .405, .150), (.034, .405, .150), (-.026, .325, .265), (.026, .325, .265), (0, .420, .225)),
      Cone(.012, .070, Brass, 6).Tip(35).Move(0, .432, .185),
      Seated(Steel, Walnut).Move(0, .300, -.045), Torus(.060, .014, Brass, 12, 5).Move(0, .515, -.045));
    foreach (var s in (int[])[-1, 1]) m.Add(Dome(.050, Steel, 10, 3).Roll(s * -58).Move(s * .078, .470, -.045));
    m.Add(Arm((-.088, .465, -.04), (-.158, .385, .065), Steel, .032), Arm((.088, .465, -.04), (.120, .385, .060), Steel, .032));
    var lance = Mesh.Of(Lathe(8, Cream, .004, (.014, -.24, Cream), (.016, -.05, Tint), (.034, -.01, Tint), (.021, .05, Cream), (.018, .20, Tint), (.016, .34, Cream), (.012, .50, Steel), (0, .62)),
      Banner(.13, .085).Turn(180).Move(-.012, .36, 0));
    m.Add(lance.Tip(24).Roll(5).Move(-.162, .385, .068));
    m.Add(Heater().Turn(38).Move(.152, .375, .085));
    return m;
  }

  internal static Mesh Wheel(double r, double w = .034) {
    var m = Lathe(14, Walnut, .005, (r, 0, Iron), (r, w, Walnut), (r * .78, w, Oak), (r * .76, w * .82, Oak));
    m.Add(Lathe(8, Brass, .003, (r * .26, -.004), (r * .22, w * 1.35)));
    for (var i = 0; i < 4; i++) m.Add(Block(r * .20, r * 1.55, w * .5, Walnut, .003).Tip(90).Turn(i * 45).Lift(w * .85));
    return m;
  }

  private static Mesh Catapult() {
    var m = new Mesh();
    foreach (var s in (int[])[-1, 1]) {
      m.Add(Block(.036, .046, .47, Oak, .009).Move(s * .105, .118, 0));
      foreach (var z in (double[])[-.150, .150]) m.Add(Wheel(.082).Roll(s * -90).Move(s * .126, .082, z));
      // A-frame.
      m.Add(Tube((s * .100, .130, .125), (s * .092, .360, .010), .018, Oak, 6), Tube((s * .100, .130, -.095), (s * .092, .360, .010), .018, Oak, 6));
      m.Add(Plate([(-.095, 0), (.105, 0), (.080, .125), (-.010, .150), (-.070, .110)], .020, Tint, .007).Turn(90).Move(s * .132, .150, .020));
      m.Add(Plate(Star(5, .034, .016), .010, Cream, .003).Turn(s * 90).Move(s * .146, .212, .018));
    }
    foreach (var z in (double[])[-.195, .195]) m.Add(Block(.25, .040, .040, Walnut, .008).Move(0, .1165, z));
    m.Add(Peg(.017, .240, Walnut, .004, 8).Lift(-.120).Roll(90).Move(0, .360, .010));
    // Throwing arm, cocked.
    V3 low = (0, .200, .165), high = (0, .505, -.150);
    // It ends inside of the cup, or the cup would hang in the air.
    m.Add(Tube(low, high + new V3(0, .0104, -.0108), .024, Birch, 7, .018));
    m.Add(Lathe(10, Walnut, .006, (.036, 0), (.072, .032), (.080, .058, Walnut.Shade), (.060, .056), (.040, .030)).Tip(-42).Move(0, .505, -.165));
    m.Add(Rock(.066, .062, .066, 22, 11, Stone, .006).Move(0, .5555, -.2105));
    // Counterweight chest.
    m.Add(Box(.115, .100, .080, Iron, .010).Move(0, .125, .150), Block(.125, .018, .090, Brass, .005).Move(0, .200, .150));
    m.Add(Tube((0, .470, -.120), (0, .140, -.185), .006, Cream, 4));
    m.Add(Flag(.36, .15, .095).Move(.105, .140, -.195));
    return m;
  }
}
