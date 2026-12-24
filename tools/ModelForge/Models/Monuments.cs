using ModelForge.Kit;
using static ModelForge.Kit.Paints;
using static ModelForge.Kit.Shapes;
using static ModelForge.Models.Buildings;
using static ModelForge.Models.Parts;

namespace ModelForge.Models;

/// <summary>
/// The wonders a player can earn, and the lighthouses in the corners of the map. They look straight at the
/// player and all wonders share a base with a step in the color of the owner, so that they feel at home on a meadow
/// as well as on a platform in the water.
/// </summary>
public static class Monuments {
  /// <summary>Top of the shared base.</summary>
  private const double FLOOR = .080;

  public static IEnumerable<Model> All() {
    foreach (var (name, build) in ((string, Func<Mesh>)[])[
      ("altar_of_peace", AltarOfPeace), ("emperors_tomb", EmperorsTomb), ("eye_of_god", EyeOfGod), ("gate_of_power", GateOfPower),
      ("grand_bazaar", GrandBazaar), ("park_of_fortune", ParkOfFortune), ("tower_of_wisdom", TowerOfWisdom), ("cult_of_ciru", CultOfCiru),
    ]) yield return new Model("buildings/" + name, build().Turn(45)) { Wades = true };
    yield return new Model("buildings/lighthouse", Lighthouse().Turn(45)) { Grounded = false };
  }

  private static Mesh Plinth(Paint floor) => Mesh.Of(
    Lathe(8, Slate, .010, (.385, 0), (.378, .034)), Lathe(8, Tint, .004, (.362, .034), (.360, .054)), Lathe(8, floor, .008, (.348, .054), (.340, FLOOR))).Smooth(false).Turn(22.5);

  /// <summary>Fire in a bowl on a slim foot.</summary>
  private static Mesh Brazier(double h, Paint metal, Paint flame, Paint heart, int seed = 4) => Mesh.Of(
    Lathe(8, metal, .003, (.030, 0), (.013, .022), (.013, h - .036), (.044, h - .006), (.040, h)),
    Rock(.033, .052, .033, 13, seed, flame, .002).Lift(h + .028), Rock(.018, .036, .018, 11, seed + 2, heart, .001).Move(.008, h + .044, .010));

  /// <summary>Little pile of star coins, not too tidy.</summary>
  private static Mesh Coins(int count, int seed, double r = .030) {
    var m = new Mesh();
    var dice = new Dice(seed);
    for (var i = 0; i < count; i++) m.Add(Lathe(10, i % 2 == 0 ? Gold : Gold.Light, .003, (r, 0), (r, .012)).Move(dice.Jitter(.006), i * .012, dice.Jitter(.006)));
    return m;
  }

  /// <summary>Banner hanging from its upper edge at the origin, with a golden charge.</summary>
  private static Mesh Drape(double w, double h) => Mesh.Of(
    Plate([(-w / 2, 0), (w / 2, 0), (w / 2, -h), (0, -h - (w * .34)), (-w / 2, -h)], .012, Gold, .003), Plate([(-w * .40, 0), (w * .40, 0), (w * .40, -h * .97), (0, -h - (w * .22)), (-w * .40, -h * .97)], .018, Tint, .003),
    Block(w * 1.25, .014, .022, Gold, .004), Plate(Star(5, w * .26, w * .12), .026, Gold, .003).Move(0, -h * .50, 0));

  /// <summary>Chubby olive leaf pointing up.</summary>
  private static Mesh OliveLeaf(double size, Paint paint) => Ball(size, paint, 7, 4).Scale(.52, 1, .34).Lift(size);

  /// <summary>Dove about to take off with a twig in its beak, standing at the origin.</summary>
  private static Mesh Dove() {
    var m = Mesh.Of(Ball(.092, Snow, 14, 9).Scale(.84, .84, 1.40).Tip(-24).Move(0, .130, -.012), Tube([(0, .150, .056), (0, .204, .098), (0, .244, .106)], [.074, .055, .046], Snow, 11), Ball(.053, Snow, 12, 8).Move(0, .256, .112), Cone(.017, .052, Pumpkin, 6).Tip(98).Move(0, .250, .156),
      Plate([(-.024, 0), (.024, 0), (.094, .160), (.046, .150), (0, .184), (-.046, .150), (-.094, .160)], .016, Snow, .005).Tip(-98).Move(0, .112, -.096));
    foreach (var s in (int[])[-1, 1]) {
      m.Add(Ball(.0115, Ink, 7, 5).Move(s * .041, .268, .140), Tube((s * .034, .080, .004), (s * .036, .004, .018), .010, Pumpkin, 5), Block(.030, .008, .042, Pumpkin, .002).Move(s * .036, .006, .030));
      m.Add(Mesh.Of(
        Plate([(0, -.030), (-.012, .060), (.046, .160), (.140, .244), (.262, .300), (.230, .232), (.246, .196), (.200, .170), (.206, .128), (.156, .108), (.152, .064), (.096, .048), (.074, -.010)], .018, Snow, .006),
        Plate([(.004, -.004), (.006, .062), (.056, .142), (.138, .206), (.160, .172), (.118, .108), (.066, .040)], .030, Cream, .006)).Scale(s, 1, 1).Turn(s * -14).Tip(-24).Move(s * .044, .170, -.010));
      foreach (var (x, a) in ((double, double)[])[(.030, 52), (.030, 128), (.062, 40), (.062, 136), (.090, 86)]) m.Add(OliveLeaf(.024, a < 90 ? Leaf : Moss).Roll(s * -a).Move(s * x, .240, .184));
      m.Add(Ball(.0125, Plum, 7, 5).Move(s * .048, .222, .190));
    }
    return m.Add(Tube((-.092, .240, .184), (.092, .240, .184), .006, Moss, 5));
  }

  /// <summary>Swords planted in the ground around an altar, and a dove that has the last word.</summary>
  private static Mesh AltarOfPeace() {
    var m = Plinth(Cream);
    m.Add(Lathe(10, Granite.Light, .008, (.215, FLOOR), (.208, .108)), Lathe(10, Cream, .008, (.122, .108), (.104, .146), (.104, .256), (.160, .292), (.178, .308), (.178, .340))).Smooth(false);
    m.Add(Block(.150, .012, .356, Tint, .003).Move(0, .345, 0), Drape(.156, .140).Move(0, .346, .184));
    // Olive garland lying on the edge.
    for (var i = 2; i <= 16; i++) {
      m.Add(OliveLeaf(.029, i % 2 == 0 ? Leaf : Moss).Tip(90).Turn(i % 2 == 0 ? 62 : 118).Move(0, .346, .156).Turn(i * 20));
      if (i % 3 == 0) m.Add(Ball(.013, Plum, 7, 5).Move(0, .352, .176).Turn((i * 20) + 10));
    }
    m.Add(Dove().Turn(-36).Move(0, .351, -.012));
    foreach (var s in (int[])[-1, 1]) {
      // Swords laid down for good, with wreaths on their hilts.
      m.Add(Sword(.300).Roll(180).Tip(s * 3).Move(s * .268, .372, .080), Torus(.036, .0115, Leaf, 10, 5).Tip(78).Move(s * .268, .330, .100), Brazier(.165, Gold, GlowPearl, GlowFire, 5 + s).Move(s * .205, FLOOR, -.200));
    }
    return m;
  }

  /// <summary>Jade pawn in a golden helmet: the last guard of the emperor.</summary>
  private static Mesh JadeGuard() => Mesh.Of(
    Box(.104, .022, .104, Granite, .005), Lathe(10, Mint, .004, (.046, .022), (.050, .050), (.033, .112), (.043, .150), (.020, .176)), Ball(.037, Mint.Light, 10, 7).Lift(.202), Dome(.042, Gold, 10, 3).Lift(.206), Block(.012, .036, .070, Gold.Light, .003).Lift(.250),
    Ball(.006, Ink, 5, 4).Move(-.014, .204, .035), Ball(.006, Ink, 5, 4).Move(.014, .204, .035), Peg(.0075, .300, Walnut, 0, 6).Move(-.056, .022, .030), Cone(.020, .062, Gold, 5).Move(-.056, .318, .030), Ball(.017, Mint, 7, 5).Move(-.052, .136, .030));

  /// <summary>Terraced tomb with its treasure rolling down the stairs.</summary>
  private static Mesh EmperorsTomb() {
    var m = Plinth(Sand);
    double y = FLOOR;
    foreach (var (w, d, h, trim) in ((double, double, double, Paint)[])[(.480, .400, .176, Gold), (.360, .300, .130, Tint), (.246, .206, .106, Gold)]) {
      m.Add(Box(w, h, d, Terracotta, .009, w * .92, d * .92).Move(0, y, -.055), Box(w * .97, .024, d * .97, trim, .006).Move(0, y + h - .014, -.055), Box(w * .86, .014, d * .84, Terracotta.Light, .002).Move(0, y + h, -.055));
      y += h + .010;
    }
    m.Add(Pyramid(.190, .150, .158, Gold, .006, .020).Move(0, y - .002, -.055), Rock(.028, .038, .028, 12, 3, GlowFire, .002).Move(0, y + .164, -.055));
    // Doorway with the seal of the owner.
    m.Add(Box(.200, .168, .050, Sand, .009, .172, .044).Move(0, FLOOR, .152), Box(.206, .024, .064, Gold, .006).Move(0, FLOOR + .164, .150), Box(.126, .140, .056, Ink, .004).Move(0, FLOOR, .152));
    m.Add(Lathe(14, Gold, .004, (.050, 0), (.048, .012)).Tip(90).Move(0, FLOOR + .078, .178), Lathe(14, Tint, .003, (.039, 0), (.037, .018)).Tip(90).Move(0, FLOOR + .078, .178), Plate(Star(5, .029, .014), .010, Gold, .002).Move(0, FLOOR + .078, .200));
    for (var i = 0; i < 2; i++) m.Add(Box(.176, .016 + (i * .016), .040, Granite.Light, .004).Move(0, FLOOR, .240 - (i * .036)));
    foreach (var s in (int[])[-1, 1]) {
      m.Add(JadeGuard().Turn(s * 10).Move(s * .178, FLOOR, .214), Drape(.070, .070).Move(s * .116, FLOOR + .302, .100), Brazier(.066, Gold, GlowFire, GlowLava, 6 + s).Move(s * .190, FLOOR + .184, .100));
    }
    return m.Add(Coins(4, 3).Move(.086, FLOOR, .284), Coins(2, 5).Move(.136, FLOOR, .292), Coins(3, 8).Move(-.098, FLOOR, .286), Coins(1, 2).Move(-.040, FLOOR, .308), Coins(1, 4).Tip(24).Move(.034, FLOOR + .008, .312), Coins(5, 9).Move(.288, FLOOR, .100), Coins(3, 6).Move(.294, FLOOR, .036), Coins(4, 7).Move(-.290, FLOOR, .090));
  }

  /// <summary>Outline of an eye, from corner to corner and back.</summary>
  private static (double, double)[] Almond(double w, double h, int steps = 9) {
    var line = new List<(double, double)>();
    for (var i = 0; i < steps; i++) line.Add((-w + (2 * w * i / steps), h * Math.Pow(Math.Sin(Math.PI * i / steps), .86)));
    for (var i = 0; i < steps; i++) line.Add((w - (2 * w * i / steps), -h * Math.Pow(Math.Sin(Math.PI * i / steps), .86)));
    return [.. line];
  }

  /// <summary>An eye that has seen every corner of the world, on a pillar standing in the middle of a compass.</summary>
  private static Mesh EyeOfGod() {
    var m = Plinth(Granite).Add(Slab(Star(4, .245, .080, .125), .014, Tint, .004).Lift(FLOOR - .004), Slab(Star(4, .325, .090), .022, Gold, .005).Lift(FLOOR - .004));
    m.Add(Box(.190, .050, .190, Slate.Light, .008).Lift(FLOOR + .010), Box(.136, .300, .136, Slate, .010, .092, .092).Lift(FLOOR + .058), Box(.142, .020, .142, Gold, .004).Lift(FLOOR + .078), Box(.112, .024, .112, Gold, .005).Lift(FLOOR + .344));
    for (var i = 0; i < 3; i++) m.Add(Hull(GlowSpirit, .002, (0, .028, 0), (.018, 0, 0), (-.018, 0, 0), (0, -.028, 0), (0, 0, .010)).Scale(1 - (i * .14)).Move(0, FLOOR + .150 + (i * .066), .062 - (i * .005)));
    // Golden cradle and the eye in it, turned up to the player.
    var eye = Mesh.Of(Plate(Almond(.262, .150), .056, Gold, .012), Plate(Almond(.226, .120), .080, Snow, .010),
      Lathe(20, Ink, .003, (.106, 0), (.104, .010)).Tip(90).Move(0, 0, .036), Lathe(20, Tint, .004, (.097, 0), (.094, .020), (.060, .030), (0, .034)).Tip(90).Move(0, 0, .036), Ball(.046, Ink, 12, 8).Scale(1, 1, .5).Move(0, 0, .064), Ball(.019, Snow.Edge, 8, 5).Scale(1, 1, .6).Move(-.030, .036, .082), Ball(.010, GlowSpirit, 7, 5).Move(.030, -.028, .080));
    for (var i = 0; i < 12; i++) eye.Add(Block(.010, .036, .008, Tint.Light, .001).Move(0, .074, .062).Roll(i * 30));
    for (var i = -5; i <= 5; i++) {
      double a = i * 21 * Math.PI / 180, length = i % 2 == 0 ? .150 : .098;
      var rim = 1 / Math.Sqrt(Math.Pow(Math.Sin(a) / .262, 2) + Math.Pow(Math.Cos(a) / .150, 2));
      eye.Add(Plate([(-.021, -.020), (.021, -.020), (0, length)], .026, i % 2 == 0 ? Gold : Mustard, .005).Roll(-i * 21).Move(Math.Sin(a) * rim, Math.Cos(a) * rim, -.006));
    }
    m.Add(eye.Tip(-18).Move(0, .640, .010));
    foreach (var s in (int[])[-1, 1]) m.Add(Tube(Curve(4, (0, .440, .004), (s * .080, .466, .004), (s * .170, .510, .004), (s * .236, .590, .000)), [.030, .030, .029, .028, .027, .025, .023, .021, .019, .016, .013, .009, .005], Brass, 8));
    return m;
  }

  /// <summary>Burning gate of a fortress, under the swords of the ten it has beaten.</summary>
  private static Mesh GateOfPower() {
    var m = Plinth(Basalt);
    foreach (var s in (int[])[-1, 1]) {
      m.Add(Mesh.Of(Box(.176, .054, .216, Slate.Shade, .009), Box(.146, .390, .184, Slate, .012, .126, .162).Lift(.050), Box(.168, .034, .206, Iron, .008).Lift(.436)).Move(s * .214, FLOOR, -.020));
      foreach (var (x, z) in ((double, double)[])[(-.056, -.072), (.056, -.072), (-.056, .072), (.056, .072)]) m.Add(Box(.044, .046, .048, Slate.Light, .006, .036, .040).Move((s * .214) + x, FLOOR + .468, z - .020));
      m.Add(Rock(.050, .086, .050, 15, 4 + s, GlowFire, .002).Move(s * .214, FLOOR + .530, -.020), Rock(.028, .060, .028, 12, 7 + s, GlowLava, .002).Move((s * .214) + .010, FLOOR + .552, .000));
      m.Add(Drape(.092, .200).Move(s * .214, FLOOR + .400, .080), Cone(.026, .090, Iron, 5).Roll(s * -82).Move(s * .282, FLOOR + .300, -.020), Cone(.026, .090, Iron, 5).Roll(s * -82).Move(s * .286, FLOOR + .190, -.020));
      m.Add(Sword(.400, .072).Scale(1.05).Roll(s * 44).Move(s * .160, FLOOR + .440, .052 + (s * .012)));
    }
    // Lintel, portcullis half way up, and the fire behind it.
    m.Add(Box(.320, .088, .150, Slate.Light, .012).Move(0, FLOOR + .330, -.020), Hull(Slate.Light, .008, (-.150, FLOOR + .335, -.080), (-.150, FLOOR + .335, .040), (-.150, FLOOR + .250, -.080), (-.150, FLOOR + .250, .040), (-.080, FLOOR + .335, -.080), (-.080, FLOOR + .335, .040)), Hull(Slate.Light, .008, (.150, FLOOR + .335, -.080), (.150, FLOOR + .335, .040), (.150, FLOOR + .250, -.080), (.150, FLOOR + .250, .040), (.080, FLOOR + .335, -.080), (.080, FLOOR + .335, .040)));
    m.Add(Box(.300, .330, .020, GlowLava, 0).Move(0, FLOOR, -.076), Plate([(-.100, 0), (.100, 0), (.082, .130), (.046, .090), (.020, .220), (-.022, .120), (-.062, .176)], .012, GlowFire, .002).Move(0, FLOOR, -.060));
    for (var i = -2; i <= 2; i++) m.Add(Mesh.Of(Peg(.0105, .150, Iron, 0, 6), Cone(.017, .040, Iron, 5).Roll(180)).Move(i * .052, FLOOR + .190, .020));
    m.Add(Block(.260, .018, .020, Iron, .004).Move(0, FLOOR + .250, .020), Buckler(.092).Move(0, FLOOR + .520, .092));
    for (var i = 0; i < 2; i++) m.Add(Box(.250, .016 + (i * .016), .056, Slate.Light, .004).Move(0, FLOOR, .180 - (i * .052)));
    return m;
  }

  /// <summary>One of those who have changed their mind, on their knees. Their old colors are still on them.</summary>
  private static Mesh Convert(Paint cloth) => Mesh.Of(
    Lathe(9, cloth, .004, (.050, 0), (.052, .018), (.030, .086), (.018, .100)).Smooth(false), Ball(.030, Birch, 9, 6).Lift(.118), Lathe(9, Olive, .003, (.034, .122), (.026, .146), (.006, .162)).Smooth(false),
    Tube((-.030, .070, .006), (-.034, .062, .070), .012, cloth, 6), Tube((.030, .070, .006), (.034, .062, .070), .012, cloth, 6)).Tip(24);

  /// <summary>An insect of gold with a heart that glows, and three newcomers who have already learned how to bow.</summary>
  private static Mesh CultOfCiru() {
    var m = Plinth(Moss);
    m.Add(Lathe(9, Mud, .010, (.232, FLOOR), (.206, .112), (.150, .140), (.120, .150, Olive)).Smooth(false).Whittle(.009, 3).Move(0, 0, -.070));
    foreach (var (r, h, x, z, seed) in ((double, double, double, double, int)[])[(.044, .080, -.200, .020, 41), (.036, .064, .196, .036, 42), (.030, .052, -.246, -.090, 43)]) m.Add(Toadstool(r, h, Plum, GlowToxic, seed, 4).Move(x, FLOOR, z));
    // The body in rings, a cage of gold around what beats inside.
    m.Add(Lathe(12, Plum, .006, (.070, .140), (.122, .186, Gold), (.128, .216, Plum), (.136, .262, Gold), (.128, .300, Plum), (.112, .340, Gold), (.080, .376, Plum), (.056, .392)).Move(0, 0, -.070), Ball(.058, GlowToxic, 13, 9).Scale(1, 1.12, .7).Move(0, .262, .052), Torus(.062, .012, Gold, 14, 5).Tip(90).Scale(1, 1.12, 1).Move(0, .262, .058));
    // Wings half open, in the colors of whoever pays for the candles.
    foreach (var s in (int[])[-1, 1]) {
      m.Add(Plate([(0, 0), (.060, .040), (.130, .150), (.150, .270), (.112, .360), (.050, .300), (.010, .160)], .022, Tint, .008).Scale(s, 1, 1).Turn(s * 14).Tip(-10).Move(s * .058, .200, -.150));
      m.Add(Plate([(.026, .050), (.092, .150), (.112, .264), (.090, .312), (.048, .250), (.024, .140)], .032, Gold, .004).Scale(s, 1, 1).Turn(s * 14).Tip(-10).Move(s * .058, .200, -.150));
      // Three arms on each side: two on the knees, two that count the faithful, two for the light.
      m.Add(Tube(Curve(2, (s * .108, .212, -.040), (s * .186, .178, .034), (s * .128, .150, .098)), [.019, .018, .016, .015, .014], Gold, 7));
      m.Add(Tube(Curve(2, (s * .118, .280, -.050), (s * .216, .270, .010), (s * .206, .218, .092)), [.018, .017, .015, .014, .012], Gold, 7), Ball(.018, Gold.Light, 7, 5).Move(s * .206, .218, .092));
      m.Add(Tube(Curve(2, (s * .092, .344, -.060), (s * .200, .372, -.020), (s * .186, .474, .012)), [.018, .017, .015, .014, .012], Gold, 7), Rock(.028, .044, .028, 13, 8 + s, GlowToxic, .002).Move(s * .186, .510, .012), Lathe(7, Walnut, .003, (.012, .462), (.030, .482)).Smooth(false).Move(s * .186, 0, .012));
      m.Add(Ball(.044, GlowToxic, 11, 7).Scale(.72, 1.12, .60).Turn(s * 24).Move(s * .056, .478, .010), Tube(Curve(3, (s * .022, .420, .012), (s * .044, .384, .052), (s * .012, .358, .064)), [.013, .012, .011, .010, .008, .006, .004], Walnut, 6));
      m.Add(Tube(Curve(3, (s * .030, .536, -.060), (s * .062, .620, -.040), (s * .122, .650, .010)), [.009, .009, .008, .008, .007, .007, .006], Walnut, 5), Ball(.016, GlowToxic, 7, 5).Move(s * .122, .650, .010));
    }
    m.Add(Ball(.088, Gold, 14, 9).Scale(1.10, .92, .90).Move(0, .470, -.064), Lathe(8, Crimson, .004, (.036, 0), (.044, .020), (.012, .056)).Smooth(false).Move(0, .540, -.060));
    // The faithful: they were enemies until not long ago.
    foreach (var (x, z, turn, cloth) in ((double, double, double, Paint)[])[(-.176, .186, 142, Crimson), (.002, .262, 180, Sky), (.182, .176, 218, Mustard)]) m.Add(Convert(cloth).Turn(turn).Move(x, FLOOR, z));
    return m;
  }

  /// <summary>Domed hall of the merchants with a ring of stalls around it.</summary>
  private static Mesh GrandBazaar() {
    var m = Plinth(Sand).Add(Mesh.Of(Lathe(8, Cream, .007, (.196, FLOOR), (.188, .104)), Lathe(8, Adobe, .006, (.166, .104), (.158, .356)), Lathe(8, Gold, .005, (.178, .352), (.182, .372), (.166, .380)), Lathe(8, Cream, .005, (.128, .378), (.124, .420))).Smooth(false).Turn(22.5));
    for (var i = -2; i <= 2; i++) {
      m.Add(Mesh.Of(Plate([(-.048, 0), (.048, 0), (.048, .120), (.030, .160), (0, .184), (-.030, .160), (-.048, .120)], .018, Cream, .004), Plate([(-.033, .004), (.033, .004), (.033, .114), (.020, .142), (0, .160), (-.020, .142), (-.033, .114)], .026, i == 0 ? Ink : GlowWindow, .002)).Move(0, .106, .152).Turn(i * 45));
      m.Add(Ball(.015, GlowFire, 7, 5).Move(0, .398, .128).Turn(i * 45));
    }
    // Onion dome with golden ribs.
    (double R, double Y)[] onion = [(.122, .418), (.146, .456), (.146, .500), (.112, .562), (.058, .612), (.024, .648), (.010, .684)];
    m.Add(Lathe(16, Tint, .003, [.. onion.Select(p => new Ring(p.R, p.Y))]));
    for (var i = 0; i < 8; i++) m.Add(Tube([.. onion.Select(p => new V3(0, p.Y, p.R + .001))], [.007, .008, .008, .007, .006, .005, .004], Gold, 5).Turn((i * 45) + 22.5));
    m.Add(Ball(.024, Gold, 9, 6).Lift(.696), Plate(Star(5, .054, .025), .022, Gold, .005).Lift(.758));
    // Stalls with fruit, spices and pots.
    (double Turn, Paint A, Paint B)[] stalls = [(-56, Crimson, Mustard), (56, Violet, Leaf), (-122, Pumpkin, Teal), (122, Rose, Sky)];
    foreach (var (turn, a, b) in stalls) {
      var stall = Stall(Tint, .200, .124);
      if (Math.Abs(turn) < 90) foreach (var (x, p) in ((double, Paint)[])[(-.056, a), (.056, b)]) {
        stall.Add(Box(.052, .018, .044, Birch, .003).Move(x, .084, .030));
        foreach (var (dx, dz) in ((double, double)[])[(-.012, -.006), (.012, -.004), (0, .012)]) stall.Add(Ball(.0140, p, 6, 4).Move(x + dx, .108, .030 + dz));
      }
      m.Add(stall.Scale(.92).Move(0, FLOOR, .252).Turn(turn));
    }
    // A carpet rolled out for the customers.
    m.Add(Box(.104, .008, .180, Crimson, .002).Move(0, FLOOR, .240), Box(.076, .010, .150, Gold, .002).Move(0, FLOOR, .240), Box(.062, .012, .136, Crimson, .002).Move(0, FLOOR, .240));
    foreach (var s in (int[])[-1, 1]) m.Add(Lathe(8, s < 0 ? Teal : Violet, .003, (.022, 0), (.034, .026), (.022, .056), (.013, .064), (.020, .076)).Move(s * .092, FLOOR, .286), Coins(3, 4 + s, .020).Move(s * .078, FLOOR, .222));
    return m;
  }

  /// <summary>Four-leaf clover lying on the lawn.</summary>
  private static Mesh Clover(double r) {
    var m = Lathe(10, Mud, .003, (r * 1.10, 0), (r * 1.02, .008));
    for (var i = 0; i < 4; i++) m.Add(Slab([(0, r * .06), (r * .40, r * .42), (r * .42, r * .74), (r * .20, r * .90), (0, r * .74), (-r * .20, r * .90), (-r * .42, r * .74), (-r * .40, r * .42)], .024, i % 2 == 0 ? Lime : Lime.Light, .005).Turn(i * 90));
    return m;
  }

  private static Mesh BlossomTree(double h, double r, int seed) => Mesh.Of(
    Tube(Curve(3, (0, 0, 0), (.012, h * .30, .004), (-.008, h * .62, 0)), Taper(.024, .015), Walnut, 7),
    Rock(r, r * .82, r, 18, seed, Blossom, .006, .10).Soften().Lift(h * .82), Rock(r * .66, r * .56, r * .66, 14, seed + 3, Rose, .005, .10).Soften().Move(r * .74, h * .66, r * .30), Rock(r * .62, r * .54, r * .62, 14, seed + 5, Blossom, .005, .10).Soften().Move(-r * .72, h * .68, r * .10));

  private static double[] Taper(double from, double to, int points = 7) => [.. Enumerable.Range(0, points).Select(i => from + ((to - from) * i / (points - 1)))];

  /// <summary>Wheel of fortune in a garden of blossoms and lucky clovers.</summary>
  private static Mesh ParkOfFortune() {
    var m = Plinth(Leaf);
    for (var i = 0; i < 16; i++) if (i is > 1 and < 15) m.Add(Box(.104, .052, .044, i % 2 == 0 ? Pine : Jungle, .012).Move(0, FLOOR - .002, .306).Turn(i * 22.5));
    m.Add(Box(.130, .010, .230, Sand, .003).Move(0, FLOOR - .002, .220));
    // The wheel: twelve fields, golden rim with pegs, a star in the middle.
    const double R = .232;
    var wheel = new Mesh();
    for (var i = 0; i < 12; i++) {
      (double, double) P(double k) => (Math.Sin((i + k) * Math.Tau / 12) * R, Math.Cos((i + k) * Math.Tau / 12) * R);
      wheel.Add(Plate([(0, 0), P(0), P(.5), P(1)], .040, i % 3 == 0 ? Tint : i % 3 == 1 ? Cream : Crimson, .003), Ball(.013, Gold.Light, 7, 5).Move(P(0).Item1 * 1.02, P(0).Item2 * 1.02, .034));
      if (i % 3 == 1) wheel.Add(Plate(Star(5, .024, .011), .052, Gold, .002).Move(P(.5).Item1 * .72, P(.5).Item2 * .72, 0));
    }
    wheel.Add(Torus(R * 1.02, .020, Gold, 24, 6).Tip(90), Lathe(12, Brass, .005, (.066, 0), (.062, .034)).Tip(90), Plate(Star(5, .052, .024), .028, Gold.Light, .006).Move(0, 0, .040));
    m.Add(wheel.Roll(8).Tip(-10).Move(0, .438, -.030));
    m.Add(Box(.330, .030, .110, Walnut, .008).Move(0, FLOOR, -.080), Hull(Crimson, .006, (-.032, .720, -.066), (.032, .720, -.066), (0, .640, -.050), (-.032, .720, -.030), (.032, .720, -.030), (0, .640, -.030)), Block(.036, .034, .100, Walnut, .006).Move(0, .712, -.090), Block(.040, .640, .034, Walnut, .007).Move(0, .400, -.124));
    foreach (var s in (int[])[-1, 1]) {
      m.Add(Tube((s * .140, FLOOR + .020, -.100), (s * .010, .440, -.092), .019, Oak, 6, .016));
      m.Add(BlossomTree(.380, .104, 5 + s).Move(s * .232, FLOOR, -.130), BlossomTree(.230, .066, 9 + s).Move(s * .270, FLOOR, .086), Clover(.062).Move(s * .150, FLOOR, .186));
      foreach (var (x, z, p) in ((double, double, Paint)[])[(.090, .120, Snow), (.216, .240, Mustard), (.100, .276, Rose), (.190, .110, Mustard)]) m.Add(Ball(.014, p, 6, 4).Move(s * x, FLOOR + .012, z));
    }
    return m.Add(Coins(1, 3, .024).Move(.030, FLOOR + .008, .250), Coins(2, 6, .024).Move(-.026, FLOOR + .008, .200));
  }

  /// <summary>Closed book lying flat with its back towards +Z.</summary>
  private static Mesh Tome(double w, double h, double d, Paint cover) {
    var m = Mesh.Of(Box(w, h * .15, d, cover, .004), Box(w, h * .15, d, cover, .004).Lift(h * .85), Box(w * .95, h * .72, d * .94, Cream, .003).Move(0, h * .14, -d * .005),
      Hull(cover, .008, (-w / 2, 0, (d / 2) - .012), (w / 2, 0, (d / 2) - .012), (-w / 2, h, (d / 2) - .012), (w / 2, h, (d / 2) - .012), (-w / 2, h * .18, (d / 2) + .016), (w / 2, h * .18, (d / 2) + .016), (-w / 2, h * .82, (d / 2) + .016), (w / 2, h * .82, (d / 2) + .016)));
    foreach (var s in (int[])[-1, 1]) m.Add(Hull(Gold, .003, ((s * w * .38) - .010, -.001, (d / 2) - .012), ((s * w * .38) + .010, -.001, (d / 2) - .012), ((s * w * .38) - .010, h + .001, (d / 2) - .012), ((s * w * .38) + .010, h + .001, (d / 2) - .012), ((s * w * .38) - .010, h * .18, (d / 2) + .021), ((s * w * .38) + .010, h * .18, (d / 2) + .021), ((s * w * .38) - .010, h * .82, (d / 2) + .021), ((s * w * .38) + .010, h * .82, (d / 2) + .021)));
    // Edges of the pages.
    for (var i = 1; i <= 3; i++) m.Add(Box(w * .957, .004, d * .946, Birch, 0).Move(0, h * (.14 + (i * .18)), -d * .005));
    return m;
  }

  private static Mesh Owl() {
    var m = Mesh.Of(Ball(.092, Mud, 14, 10).Scale(1, 1.18, .92).Lift(.104), Ball(.070, Cream, 12, 8).Scale(1, 1.12, .60).Move(0, .086, .050), Hull(Mud, .012, (-.082, .170, -.040), (.082, .170, -.040), (-.090, .196, .030), (.090, .196, .030), (-.064, .240, .000), (.064, .240, .000), (-.070, .160, .052), (.070, .160, .052), (-.060, .226, .056), (.060, .226, .056)));
    for (var row = 0; row < 3; row++) for (var i = -1; i <= 1; i++) if (row != 1 || i != 0) m.Add(Hull(Clay, .001, (-.010, .008, 0), (.010, .008, 0), (0, -.008, 0), (0, 0, .007)).Move(i * .024, .122 - (row * .028), .090 - (Math.Abs(row - 1) * .004) - (Math.Abs(i) * .005)));
    foreach (var s in (int[])[-1, 1]) {
      m.Add(Lathe(12, Cream, .004, (.043, 0), (.038, .012)).Tip(84).Turn(s * 10).Move(s * .037, .198, .054), Lathe(10, GlowFire, .002, (.027, 0), (.022, .008)).Tip(84).Turn(s * 10).Move(s * .037, .198, .066), Ball(.014, Ink, 8, 5).Scale(1, 1, .5).Move(s * .037, .199, .078));
      m.Add(Cone(.024, .056, Mud, 5).Roll(s * -24).Move(s * .066, .222, .010), Hull(Walnut, .007, (s * .080, .150, .030), (s * .084, .150, -.050), (s * .110, .096, .020), (s * .104, .096, -.050), (s * .074, .024, -.040), (s * .080, .030, .000), (s * .066, .100, .0)));
      for (var i = -1; i <= 1; i++) m.Add(Ball(.012, Pumpkin, 6, 4).Scale(.8, .7, 1.4).Move((s * .034) + (i * .014), .006, .066));
    }
    // Scholar's cap in the color of the owner.
    return m.Add(Cone(.015, .034, Pumpkin, 5).Tip(150).Move(0, .194, .074), Lathe(10, Tint.Shade, .004, (.060, .228), (.058, .262)), Block(.166, .014, .166, Tint, .004).Turn(45).Tip(-6).Lift(.268), Ball(.012, Gold, 7, 5).Lift(.280), Tube([(0, .280, 0), (.070, .278, .040), (.092, .262, .054), (.094, .216, .056)], [.005], Gold, 5), Cone(.013, .036, Gold, 6).Move(.094, .190, .056));
  }

  /// <summary>Every floor of this tower is a book; the owl on top has read them all.</summary>
  private static Mesh TowerOfWisdom() {
    var m = Plinth(Cream);
    var y = FLOOR;
    (double W, double H, double D, double Turn, Paint Cover)[] shelf = [(.380, .112, .310, 0, Crimson), (.340, .088, .280, 13, Tint), (.310, .100, .256, -11, Pine), (.280, .084, .236, 9, Mustard), (.256, .096, .220, -7, Tint)];
    for (var i = 0; i < shelf.Length; i++) {
      var (w, h, d, turn, cover) = shelf[i];
      var book = Tome(w, h, d, cover);
      if (i == 0) book.Add(Door(.064, .084, Gold).Move(0, 0, (d / 2) + .016));
      else book.Add(Window(.040, .044).Move(-w * .13, h * .5, (d / 2) + .014), Window(.040, .044).Move(w * .13, h * .5, (d / 2) + .014));
      m.Add(book.Turn(turn).Move(0, y, -.030));
      y += h;
    }
    // Ribbon hanging out of the third book, and an open one as a perch.
    m.Add(Plate([(-.018, 0), (.018, 0), (.018, -.130), (0, -.108), (-.018, -.130)], .008, Crimson, .002).Turn(-11).Move(.082, FLOOR + .290, .108));
    m.Add(Box(.300, .014, .200, Walnut, .004).Move(0, y, -.030));
    foreach (var s in (int[])[-1, 1]) m.Add(Hull(Cream, .004, (0, y + .014, -.124), (0, y + .014, .064), (0, y + .034, -.124), (0, y + .034, .064), (s * .070, y + .054, -.122), (s * .070, y + .054, .062), (s * .142, y + .014, -.120), (s * .142, y + .014, .060), (s * .142, y + .034, -.120), (s * .142, y + .034, .060)));
    m.Add(Owl().Scale(1.10).Move(0, y + .036, -.040));
    // Ladder, ink and quill, a rolled up map.
    foreach (var s in (int[])[-1, 1]) m.Add(Tube(((s * .024) + .212, FLOOR, .200), ((s * .020) + .176, FLOOR + .216, .118), .008, Oak, 5));
    for (var i = 0; i < 5; i++) m.Add(Block(.050, .009, .012, Oak, .002).Move(.206 - (i * .0068), FLOOR + .034 + (i * .038), .187 - (i * .0144)));
    m.Add(Lathe(8, Navy, .004, (.044, 0), (.046, .034), (.022, .048), (.026, .060)).Move(-.232, FLOOR, .150), Frond(.190, .050, Snow, 120, .008).Tip(-16).Roll(-22).Move(-.232, FLOOR + .040, .150), Lathe(9, Cream, .004, (.020, -.075), (.020, .075)).Tip(90).Turn(66).Move(-.090, FLOOR + .020, .262), Lathe(9, Crimson, .002, (.0225, -.010), (.0225, .010)).Tip(90).Turn(66).Move(-.090, FLOOR + .020, .262));
    return m;
  }

  /// <summary>Lighthouse on its own rocks. It belongs to nobody, so nothing on it is painted by a player.</summary>
  private static Mesh Lighthouse() {
    var m = Mesh.Of(Rock(.235, .115, .225, 24, 5, Granite, .012, .10).Lift(.010), Rock(.120, .090, .110, 15, 8, Slate, .009, .12).Move(.170, .000, .090), Rock(.110, .080, .100, 14, 12, Slate, .009, .12).Move(-.170, -.004, .080), Rock(.100, .090, .090, 14, 21, Granite.Shade, .008, .12).Move(.070, -.006, .200), Rock(.080, .050, .070, 12, 31, Slate, .007, .12).Move(-.080, .000, .216), Rock(.110, .080, .110, 14, 17, Slate, .009, .12).Move(-.030, .000, -.180));
    // Tower: red and white, slimmer towards the top.
    m.Add(Lathe(12, Granite.Light, .008, (.150, .090), (.142, .132)), Lathe(12, Cream, .004, (.122, .130, Cream), (.112, .236, Crimson), (.103, .336, Cream), (.094, .436, Crimson), (.086, .532, Cream), (.082, .590)));
    m.Add(Lathe(12, Iron, .005, (.088, .574), (.128, .600), (.130, .618)), Torus(.124, .006, Iron, 14, 4).Lift(.672));
    for (var i = 0; i < 12; i++) m.Add(Peg(.0055, .056, Iron, 0, 4).Move(0, .616, .124).Turn(i * 30));
    // The lamp.
    m.Add(Lathe(8, GlowFire, 0, (.070, .616, GlowLava), (.070, .640, GlowFire), (.070, .656, GlowPearl), (.070, .694, GlowFire), (.070, .724)).Smooth(false), Lathe(8, Iron, .003, (.076, .612), (.076, .632)).Smooth(false));
    for (var i = 0; i < 8; i++) m.Add(Peg(.0065, .108, Iron, 0, 4).Move(0, .616, .072).Turn(i * 45));
    m.Add(Lathe(12, Crimson, .006, (.100, .718), (.104, .732), (.070, .778), (.026, .826), (0, .834)), Ball(.020, Brass, 9, 6).Lift(.842), Peg(.005, .070, Iron, 0, 5).Lift(.850), Plate([(-.050, -.006), (.020, -.006), (.020, -.020), (.054, 0), (.020, .020), (.020, .006), (-.050, .006)], .008, Brass, .002).Turn(20).Lift(.896));
    // Door with steps cut in the rock, two windows, something left on the shore.
    m.Add(Door(.056, .086, Walnut).Move(0, .130, .114), Window(.030, .038).Move(0, .300, .106), Window(.030, .038).Move(0, .488, .090));
    for (var i = 0; i < 4; i++) m.Add(Box(.090, .030, .044, Granite.Light, .004).Move(0, .098 - (i * .026), .150 + (i * .032)));
    return m.Add(Barrel(.026, .056).Move(.128, .096, .050), Crate(.046).Turn(20).Move(-.134, .094, .040));
  }
}
