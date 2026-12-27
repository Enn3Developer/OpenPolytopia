using ModelForge.Kit;
using static ModelForge.Kit.Paints;
using static ModelForge.Kit.Shapes;
using static ModelForge.Models.Heads;
using static ModelForge.Models.Parts;
using static ModelForge.Models.Special.Handiwork;
using static ModelForge.Models.Units;

namespace ModelForge.Models.Special;

/// <summary>The sacred geese. In the year 390 before Christ they were the only ones in Rome who heard the enemy climb, and they have never let anybody sleep since.</summary>
public sealed class Imperius() : Edition("imperius") {
  // How to make a goose --------------------------------------------------------------------------------------------------------------------

  /// <param name="open">How loud it is.</param>
  /// <param name="anger">There is always some.</param>
  private static Mesh Face(double open = 14, double anger = 16) {
    var m = Ball(R, Snow, 18, 12).Move(_center).Add(Eyes(33, 13), Cheeks(50, -7));
    foreach (var s in _sides) m.Add(Pin(Block(.050, .015, .018, Granite.Shade, .004).Roll(s * -anger), s * 31, 29, R + .003));
    return m.Add(Pin(Beak(open), 0, -6, R + .012));
  }

  /// <summary>Wide where it begins, with a nail at the end, and a tongue that nobody has asked for an opinion.</summary>
  private static Mesh Beak(double open) {
    var top = Hull(Pumpkin, .007, (-.054, -.002, -.030), (.054, -.002, -.030), (-.036, .044, -.024), (.036, .044, -.024), (-.046, -.004, .046), (.046, -.004, .046), (-.026, .020, .056), (.026, .020, .056), (-.032, -.006, .094), (.032, -.006, .094), (-.018, .006, .100), (.018, .006, .100), (0, -.008, .114));
    foreach (var s in _sides) top.Add(Ball(.0062, Ink, 6, 4).Scale(1, .7, 1.6).Move(s * .018, .0325, .024));
    var low = Hull(Pumpkin.Shade, .005, (-.046, .000, -.030), (.046, .000, -.030), (-.038, -.022, -.030), (.038, -.022, -.030), (-.038, .000, .046), (.038, .000, .046), (-.020, -.016, .046), (.020, -.016, .046), (-.022, .000, .084), (.022, .000, .084), (0, -.010, .088));
    low.Add(Hull(Coral, .004, (-.022, -.002, -.01), (.022, -.002, -.01), (-.018, .006, .050), (.018, .006, .050), (0, .010, .066), (0, -.002, .068)));
    return Mesh.Of(top.Tip(-open * .3), low.Tip(open * .7).Move(0, -.005, 0));
  }

  /// <summary>Turned like everybody else's body, but with a neck.</summary>
  private static Mesh Body(Paint cloth, Paint belt, double wide = 1) => Lathe(14, cloth, .007, (.128 * wide, .046, cloth.Shade), (.136 * wide, .076, cloth), (.110 * wide, .190, belt), (.113 * wide, .216, cloth), (.120 * wide, .290),
    (.100 * wide, .344, Snow), (.074, .372, Snow), (.060, .410), (.058, .470));
  private static readonly V3 _collar = (0, .440, 0);

  private static Mesh Tail(double y, double z, double k = 1) {
    var m = new Mesh();
    foreach (var (a, h, tip) in ((double, double, double)[])[(-34, .150, -50), (34, .150, -50), (-13, .178, -44), (13, .178, -44)]) m.Add(Plate(Petal(.070 * k, h * k), .026, Math.Abs(a) < 20 ? Snow : Snow.Shade, .009).Roll(a).Tip(tip).Move(0, y - (Math.Abs(a) * .0004), z));
    return m;
  }

  private static Mesh Foot(Paint? web = null) => Hull(web ?? Pumpkin, .005, (-.014, .018, -.020), (.014, .018, -.020), (-.018, 0, -.024), (.018, 0, -.024), (-.044, 0, .050), (0, 0, .066), (.044, 0, .050), (-.036, .010, .044), (0, .012, .058), (.036, .010, .044));
  private static Mesh Feet(double x, double z, double turn = 10) => Mesh.Of(Foot().Turn(-turn).Move(-x, .042, z), Foot().Turn(turn).Move(x, .042, z));

  /// <summary>An arm that is a wing: long feathers hang from it.</summary>
  private static Mesh Wing(V3 shoulder, V3 hand, double r = .038, Paint? sleeve = null, V3? elbow = null) {
    var side = Math.Sign(shoulder.X);
    var bend = elbow ?? (V3.Lerp(shoulder, hand, .5) + new V3(side * .022, .004, -.012));
    var m = Mesh.Of(Tube([shoulder, bend, V3.Lerp(bend, hand, .84)], [r * 1.15, r * 1.02, r * .92], sleeve ?? Snow, 8), Ball(r * .96, Snow, 9, 6).Move(hand));
    // All three hang in one plane, wherever the hand is, and the one in the middle lies on the other two.
    V3 face = new V3(0, 0, 1).Rotate((0, 1, 0), 90 - (side * 14)).Rotate((1, 0, 0), 206), middle = V3.Lerp(bend, hand, .50);
    foreach (var (t, h) in ((double, double)[])[(.22, .100), (.50, .088), (.76, .070)]) {
      var at = V3.Lerp(bend, hand, t);
      m.Add(Plate(Petal(.046, h * r / .038), t is .50 ? .0205 : .018, t is .50 ? Snow.Light : Snow, .006).Turn(90 - (side * 14)).Tip(206).Move(at - (face * face.Dot(at - middle)) + new V3(side * .004, -.012, -.010)));
    }
    return m;
  }

  /// <summary>The next generation. It stands on the ground, a hand high, and has questions.</summary>
  private static Mesh Gosling(double look = 0, bool legs = true) {
    var head = Mesh.Of(Ball(.050, Straw, 12, 8), Hull(Pumpkin, .003, (-.017, .000, .040), (.017, .000, .040), (-.012, .014, .038), (.012, .014, .038), (-.013, -.004, .072), (.013, -.004, .072), (0, .004, .078), (0, -.012, .044)), Hull(Straw.Shade, .002, (-.006, .044, -.004), (.006, .044, -.004), (0, .072, -.012), (0, .044, .010)));
    foreach (var s in _sides) head.Add(Ball(.0085, Ink, 7, 5).Scale(1, 1.4, .6).Move(s * .022, .012, .041), Ball(.0028, Snow.Edge, 5, 4).Move((s * .022) + .003, .018, .046));
    var m = Mesh.Of(Lathe(10, Straw, .004, (.044, .012), (.064, .044), (.056, .092), (.030, .124)).Scale(1, 1, 1.12), head.Tip(-8).Turn(look).Move(0, .154, .008));
    foreach (var s in _sides) {
      m.Add(Plate(Petal(.040, .062), .012, Straw.Shade, .004).Turn(90).Tip(200).Move(s * .058, .100, .006));
      if (legs) m.Add(Foot().Scale(.50).Turn(s * 12).Move(s * .026, 0, .014), Peg(.006, .024, Pumpkin.Shade, 0, 5).Move(s * .026, .004, .008));
    }
    return m.Add(Plate(Petal(.036, .050), .012, Straw.Shade, .004).Tip(-56).Move(0, .052, -.050));
  }

  private static Mesh Egg(double r, Paint? shell = null) => Lathe(12, shell ?? Gold, 0, (0, -r * 1.12), (r * .62, -r * .92), (r * .96, -r * .28), (r * .94, r * .22), (r * .66, r * .86), (r * .30, r * 1.20), (0, r * 1.30));

  /// <summary>Straw, bent into a ring by somebody with a beak.</summary>
  private static Mesh Nest(double r, int seed) {
    var (m, dice) = (Mesh.Of(Torus(r, r * .30, Straw, 13, 6).Whittle(r * .06, seed), Torus(r * .84, r * .24, Straw.Shade, 11, 5).Whittle(r * .05, seed + 1).Lift(-r * .24), Lathe(10, Mud, 0, (r * .80, -r * .20), (r * .80, -r * .06))), new Dice(seed));
    for (var i = 0; i < 9; i++) {
      double a = (i * 40) + dice.Jitter(14), lean = dice.Range(50, 80);
      m.Add(Peg(r * .035, r * dice.Range(.8, 1.2), i % 3 == 0 ? Birch : Straw.Light, 0, 4).Lift(-r * .5).Roll(lean).Turn(a).Move(Math.Sin(a * Math.PI / 180) * r, r * dice.Range(.05, .28), Math.Cos(a * Math.PI / 180) * r));
    }
    return m;
  }

  public override Mesh Head() => Face(18).Add(Galea());

  // On foot --------------------------------------------------------------------------------------------------------------------------------

  /// <summary>Bands of steel around the chest.</summary>
  private static Mesh Bands() => Mesh.Of(Lathe(14, Steel, .005, (.116, .222), (.124, .228), (.124, .246), (.117, .250)), Lathe(14, Steel, .005, (.119, .252), (.127, .258), (.127, .276), (.120, .280)), Lathe(14, Steel, .005, (.116, .282), (.124, .288), (.120, .306), (.108, .312)),
    Dome(.056, Steel, 10, 3).Roll(60).Move(-.102, .305, 0), Dome(.056, Steel, 10, 3).Roll(-60).Move(.102, .305, 0));

  private static Mesh Warrior() => Mesh.Of(
    Stand(), Body(Tint, Mud), Feet(.056, .098), Tail(.128, -.092), Bands(), Block(.036, .030, .016, Brass, .005).Move(0, .203, .112),
    Wing((-.108, .315, 0), (-.190, .226, .100)), Wing((.108, .315, 0), (.168, .228, .115)),
    Sword().Tip(-4).Roll(13).Move(-.194, .228, .108), Buckler().Turn(18).Move(.187, .236, .149));

  private static Mesh Archer() {
    var m = Mesh.Of(Stand(), Body(Tint, Mud, .96), Feet(.056, .098),
      Torus(.1235, .0125, Mud, 20, 5).Scale(1, 1.30, 1).Tip(4).Roll(-36).Move(0, .268, .002),
      Wing((-.100, .318, 0), (-.150, .215, .105), .034), Wing((.100, .318, 0), (.196, .275, .125), .034), Bow(.46).Turn(72).Move(.186, .275, .118));
    // The arrows fly so well because of the feathers. They are its own.
    m.Add(Mesh.Of(Peg(.0070, .25, Birch, 0, 5), Cone(.018, .045, Steel, 6).Lift(.245), Plate(Petal(.046, .076), .009, Snow, .003).Lift(-.030), Plate(Petal(.046, .076), .009, Snow.Shade, .003).Turn(90).Lift(-.030)).Tip(62).Turn(-18).Move(-.148, .215, .060));
    var quiver = Lathe(9, Mud, .006, (.038, 0, Mud), (.046, .17, Brass), (.046, .186, Mud));
    foreach (var (x, z, h, a) in ((double, double, double, double)[])[(-.018, .012, .150, 12), (.018, .010, .160, 70), (.0, -.018, .145, 130), (.004, .002, .175, 40)]) quiver.Add(Peg(.0055, .10, Birch, 0, 5).Move(x, h - .06, z), Plate(Petal(.046, .086), .009, a > 60 ? Snow.Shade : Snow, .003).Turn(a).Move(x, h + .020, z));
    m.Add(quiver.Roll(-22).Tip(-10).Move(-.030, .200, -.125));
    // Which has consequences, and a plaster.
    m.Add(Ball(.060, Blossom, 10, 7).Scale(1.1, .86, .42).Tip(12).Move(.012, .118, -.118));
    foreach (var a in (double[])[-38, 38]) m.Add(Block(.062, .017, .010, Cream, .003).Roll(a).Tip(12).Move(.012, .118, -.1455 - (a > 0 ? .003 : 0)));
    return m.Add(Plate(Petal(.040, .092), .018, Snow, .006).Tip(-62).Roll(8).Move(.014, .158, -.112));
  }

  /// <summary>The shield of the legions, bent around whoever is behind it, with wings and an egg on it.</summary>
  private static Mesh Scutum(double k = 1) {
    var m = Mesh.Of(Block(.250, .400, .020, Brass, .008), Block(.226, .376, .026, Tint, .006), Lathe(12, Brass, .004, (.046, .010), (.046, .018), (.030, .024)).Smooth(false).Tip(90), Egg(.024).Scale(1, 1.1, .8).Move(0, -.002, .030));
    foreach (var s in _sides) {
      foreach (var up in _sides) for (var i = 0; i < 3; i++) m.Add(Plate(Petal(.022, .080 - (i * .012)), .008, Gold, .002).Roll(s * (up > 0 ? -(38 + (i * 24)) : -(142 - (i * 24)))).Move(s * .026, up * (.030 + ((2 - i) * .007)), .015));
      m.Add(Plate(Star(4, .024, .008), .008, Cream, 0).Move(s * .078, .150, .0145), Plate(Star(4, .024, .008), .008, Cream, 0).Move(s * .078, -.150, .0145));
    }
    return m.Refine(.085).Map(p => p with { Z = p.Z - (p.X * p.X * 3.0) }).Scale(k);
  }

  private static Mesh Defender() => Mesh.Of(
    Stand(), Body(Tint, Iron, 1.08), Feet(.060, .100), Tail(.128, -.100),
    Lathe(14, Iron, .007, (.116, .240), (.132, .296), (.104, .346), (.076, .362)), Dome(.058, Iron, 10, 3).Roll(62).Move(-.106, .306, 0), Dome(.058, Iron, 10, 3).Roll(-62).Move(.106, .306, 0),
    Wing((-.112, .312, 0), (-.200, .235, .080), .040), Wing((.112, .312, 0), (.130, .240, .130), .040),
    Spear(.615, .195).Tip(-3).Roll(4).Move(-.204, .235, .085), Scutum().Turn(12).Tip(-5).Move(.082, .252, .200),
    // Some have come along to learn something.
    Gosling(-24).Scale(.84).Turn(-16).Move(-.106, .042, .128));

  private static Mesh Swordsman() {
    // The muscles are made of brass, and the rest is made of bread.
    var m = Mesh.Of(Stand(), Lathe(14, Tint, .007, (.136, .046, Tint.Shade), (.144, .076, Tint), (.128, .176, Mud), (.132, .200, Brass), (.146, .262, Brass), (.132, .324, Brass), (.100, .356, Snow), (.074, .378, Snow), (.060, .412), (.058, .470)), Feet(.064, .106), Tail(.120, -.104));
    foreach (var s in _sides) {
      m.Add(Ball(.040, Brass.Light, 10, 6).Scale(1.15, .80, .42).Tip(-10).Turn(s * 22).Move(s * .048, .306, .118));
      for (var i = 0; i < 2; i++) m.Add(Ball(.022, Brass.Light, 8, 5).Scale(1.1, .75, .42).Turn(s * 12).Move(s * .023, .264 - (i * .032), .1395 - (i * .003)));
      m.Add(Dome(.068, Tint, 12, 3, .92).Roll(s * -56).Move(s * .114, .308, 0), Torus(.066, .0085, Brass, 12, 5).Roll(s * -56).Move(s * .114, .308, 0));
      m.Add(Lathe(10, Gold, .003, (.018, 0), (.018, .008)).Smooth(false).Tip(90).Turn(s * 34).Move(s * .088, .240, .112), Lathe(10, s < 0 ? Steel : Gold, .003, (.015, 0), (.015, .008)).Smooth(false).Tip(90).Turn(s * 34).Move(s * .084, .204, .108));
    }
    for (var i = -3; i <= 3; i++) m.Add(Box(.032, .074, .012, i % 2 == 0 ? Mud : Mud.Light, .004).Move(0, .100, .140).Turn(i * 17));
    m.Add(Cape(Tint.Shade), Wing((-.118, .306, .01), (-.180, .236, .125), .038), Wing((.118, .306, .01), (.160, .205, .110), .038));
    return m.Add(Sword(.44, .076).Tip(-6).Roll(17).Move(-.184, .236, .132));
  }

  private static Mesh Laurel() {
    var m = new Mesh();
    for (var i = 0; i < 7; i++) foreach (var s in _sides) m.Add(Pin(Hull(i % 2 == 0 ? Leaf : Moss, .003, (0, .046, .000), (.019, .010, .000), (-.019, .010, .000), (0, -.016, -.004), (0, .012, .013)).Roll(s * -(62 + (i % 2 * 26))), s * (12 + (i * 24)), 42 - (i * 5) + (i % 2 * 4), R + .001));
    return m.Add(Pin(Ball(.015, Gold, 8, 5), 0, 42, R + .008));
  }

  private static Mesh MindBender() {
    // It reads the future out of the way in which the chickens eat. In Rome that was a job.
    var m = Mesh.Of(Stand(), Lathe(14, Tint, .007, (.146, .046, Gold), (.150, .066, Tint), (.116, .200), (.108, .290), (.092, .344, Snow), (.070, .370, Snow), (.058, .410), (.056, .470)).Front(Cream, 20, .07, .34), Feet(.056, .118), Tail(.120, -.104));
    // The end of the toga goes over the arm. That's how one can tell that somebody doesn't have to work.
    m.Add(Torus(.118, .026, Cream, 20, 6).Scale(1.02, 1.42, 1).Roll(34).Move(.004, .256, 0));
    V3 staff = (-.200, .262, .092), bowl = (.186, .284, .112);
    m.Add(Wing((-.098, .318, 0), staff, .036), Wing((.098, .318, 0), bowl + new V3(-.006, -.016, -.006), .036, Tint));
    // The crooked staff, and an egg that hangs in it on a thread. It glows, but it doesn't say why.
    var crook = Curve(4, (0, .340, 0), (0, .420, .010), (0, .486, .062), (0, .452, .122), (0, .396, .108));
    m.Add(Mesh.Of(Peg(.015, .56, Walnut, .003, 7).Lift(-.216), Tube([.. crook], [.. crook.Select((_, i) => .015 - (i * .0004))], Walnut, 7), Ball(.017, Gold, 8, 5).Move(crook[^1]), Torus(.017, .006, Gold, 10, 5).Lift(.330), Tube((0, .478, .056), (0, .428, .050), .0028, Gold, 4), Egg(.036, GlowWindow).Move(0, .384, .050)).Turn(-26).Move(staff));
    m.Add(Lathe(12, Gold, .004, (.024, -.012), (.046, .010), (.050, .024), (.040, .022, Straw), (0, .028, Straw)).Move(bowl), Gosling(40, false).Scale(.50).Tip(24).Move(bowl + new V3(.014, .016, -.004)));
    return m.Add(Face(6, 6).Add(Laurel()).Tip(-14).Move(_collar));
  }

  private static Mesh Cloak() {
    // A perfectly normal citizen, a little tall for his age.
    var m = Mesh.Of(Stand(), Hooded(Basalt));
    m.Add(Beak(4).Scale(.62).Tip(-8).Move(0, .474, .128));
    // The one below would like to see something, too.
    m.Add(Hull(Ink.Shade, .004, (-.050, .150, .112), (.050, .150, .112), (-.056, .206, .096), (.056, .206, .096), (0, .238, .086), (0, .126, .122), (-.044, .152, .134), (.044, .152, .134), (0, .230, .110), (0, .130, .142)));
    foreach (var s in _sides) {
      m.Add(Ball(.0125, GlowMagic, 8, 5).Scale(1, 1.35, .5).Tip(-10).Move(s * .024, .192, .1265));
      m.Add(Hull(Basalt.Light, .005, (s * .046, .116, .128), (s * .066, .116, .124), (s * .058, .206, .106), (s * .078, .206, .098), (s * .004, .252, .098), (s * .016, .262, .092), (s * .050, .118, .146), (s * .062, .206, .124), (s * .004, .250, .112)));
      m.Add(Arm((s * .108, .300, .02), (s * .182, .235, .120), Basalt.Shade, .034).Repaint((_, _, p) => p.Ramp == Birch.Ramp ? Snow with { Step = p.Step } : p));
      m.Add(Foot().Turn(s * 14).Move(s * .062, .042, .124));
    }
    m.Add(Hull(Pumpkin, .003, (-.017, .166, .134), (.017, .166, .134), (0, .180, .132), (-.013, .160, .166), (.013, .160, .166), (0, .168, .170), (0, .154, .136)), Foot(Pumpkin.Shade).Scale(.8).Turn(30).Move(.012, .042, .150));
    for (var i = 0; i < 2; i++) m.Add(Lathe(8, Brass, .002, (.012, 0), (.010, .007)).Tip(76).Move(0, .276 + (i * .036), .112 - (i * .010)));
    return m.Add(Dagger().Roll(180).Tip(24).Move(-.184, .236, .124), Dagger().Tip(18).Roll(-14).Move(.184, .236, .124));
  }

  private static Mesh Thief() {
    // Peace was discussed, and rejected.
    var m = Mesh.Of(Lathe(14, Ink, .007, (.118, .046, Mud), (.126, .074, Mud), (.100, .176, Tint), (.104, .208, Ink), (.110, .274), (.092, .326, Snow), (.070, .352, Snow), (.058, .386), (.056, .440)), Feet(.060, .100, 16), Tail(.128, -.084), Stand());
    var head = Face(5, 26);
    // A scarf across the forehead, knotted behind.
    head.Add(Lathe(18, Tint, .006, (.1330, .036), (.1400, .042), (.1200, .084), (.1130, .086)).Tip(-14).Move(_center).Move(0, .002, .000), Ball(.022, Tint, 8, 6).Move(0, .176, -.134));
    foreach (var s in _sides) head.Add(Plate([(-.010, 0), (.010, 0), (.026, .080), (.032, .128), (.004, .112), (-.022, .130), (-.024, .080)], .014, s < 0 ? Tint : Tint.Light, .005).Tip(-118).Turn(s * 24).Move(0, .176, -.140).Wind(p => Math.Clamp((-.14 - p.Z) * 6, 0, 1)));
    // Held where others have a smile.
    head.Add(Mesh.Of(Plate([(.0, -.024), (.100, -.026), (.150, -.018), (.186, .0), (.150, .018), (.100, .026), (.0, .024)], .020, Steel, .008), Block(.022, .074, .032, Brass, .006).Move(-.006, 0, 0), Lathe(8, Walnut, .003, (.015, 0, Walnut), (.018, .030, Walnut), (.014, .062)).Roll(90).Move(-.012, 0, 0), Ball(.021, Brass, 8, 5).Move(-.080, 0, 0))
      .Roll(-5).Tip(-10).Move(.004, .098, .236));
    m.Add(head.Tip(8).Move(0, .408, .020));
    foreach (var s in _sides) {
      // Wings thrown back: it is already on its way.
      V3 shoulder = (s * .080, .290, -.004), hand = (s * .180, .322, -.082);
      m.Add(Tube([shoulder, V3.Lerp(shoulder, hand, .5) + new V3(0, .016, .006), hand], [.048, .042, .034], Snow, 8), Ball(.035, Snow, 9, 6).Move(hand));
      for (var i = 0; i < 4; i++) m.Add(Plate(Petal(.048, .136 - (i * .013)), .018, i % 2 == 0 ? Snow : Snow.Shade, .006).Roll(s * (-24 - (i * 24))).Tip(-24).Move(hand + new V3(s * -.006, -.004 - (i * .006), -.004 - (i * .006))));
    }
    return m.Add(Dagger().Roll(150).Move(.070, .216, .100));
  }

  private static Mesh Giant() {
    // Juno's own. It isn't fat, it's holy.
    var m = Mesh.Of(Stand(.295), Lathe(16, Snow, .010, (.196, .050, Tint.Shade), (.216, .100, Tint), (.222, .190, Walnut), (.228, .226, Snow), (.232, .330), (.206, .430), (.150, .510), (.108, .560), (.090, .620), (.086, .660)));
    m.Add(Foot().Scale(1.75).Turn(-10).Move(-.092, .042, .168), Foot().Scale(1.75).Turn(10).Move(.092, .042, .168), Tail(.180, -.196, 1.55));
    // The buckle is an egg, and the cloth is worn over one shoulder, as in the portraits.
    m.Add(Lathe(12, Brass, .005, (.052, 0), (.052, .016)).Smooth(false).Tip(84).Move(0, .208, .222), Egg(.030).Move(0, .206, .246));
    m.Add(Tube([.. Curve(5, (-.150, .500, .070), (-.040, .420, .196), (.110, .320, .212), (.206, .250, .110)).Select(p => p)], [.034, .038, .042, .044, .046, .048, .050, .050, .050, .050, .050, .050, .050, .048, .046, .044], Tint, 8), Tube(Curve(5, (-.150, .500, .070), (-.150, .480, -.090), (.020, .380, -.220), (.206, .250, .110 - .150)), [.034, .040, .046, .050, .052, .054, .055, .055, .055, .055, .055, .054, .052, .050, .048, .044], Tint, 8));
    m.Add(Lathe(10, Gold, .004, (.030, 0), (.030, .014)).Smooth(false).Tip(64).Turn(-52).Move(-.158, .506, .100));
    foreach (var s in _sides) {
      V3 shoulder = (s * .156, .456, 0), hand = s < 0 ? (-.292, .300, .150) : (.268, .262, .108), bend = s < 0 ? (-.290, .380, .040) : (.330, .350, .000);
      m.Add(Tube([shoulder, V3.Lerp(shoulder, bend, .5), bend, V3.Lerp(bend, hand, .5), hand], [.076, .072, .068, .062, .056], Snow, 10), Ball(.082, Snow, 10, 7).Move(shoulder), Ball(.076, Snow, 9, 6).Move(bend), Ball(.062, Snow, 10, 7).Move(hand));
      foreach (var (t, h) in ((double, double)[])[(.05, .190), (.35, .180), (.65, .150)]) m.Add(Plate(Petal(.080, h), .026, t is > .2 and < .5 ? Snow.Shade : Snow, .009).Turn(90 - (s * 16)).Tip(204).Move(V3.Lerp(bend, hand, t) + new V3(s * .006, -.024, -.016)));
    }
    // It used to hold up a roof.
    var column = Mesh.Of(Lathe(10, Cream, .008, (.056, -.150, Cream), (.056, -.118, Cream), (.040, -.100), (.050, .360), (.054, .400)).Smooth(false), Lathe(10, Cream, .008, (.052, .380), (.074, .412), (.078, .440)).Smooth(false), Box(.176, .036, .150, Cream, .010).Lift(.436), Rock(.060, .040, .056, 12, 9, Cream.Shade, .006).Move(.040, .486, .014), Rock(.040, .030, .040, 10, 12, Cream, .005).Move(-.044, .482, -.020));
    foreach (var s in _sides) column.Add(Lathe(10, Gold, .004, (.030, 0), (.030, .154)).Smooth(false).Tip(90).Move(s * .074, .424, -.077));
    return m.Add(column.Tip(-14).Roll(20).Move(-.292, .300, .150));
  }

  // On something else ----------------------------------------------------------------------------------------------------------------------

  private static Mesh Wolf() {
    Paint fur = Stone, back = Stone.Shade;
    var m = Mesh.Of(
      Hull(fur, .013, (-.056, .150, -.150), (.056, .150, -.150), (-.060, .236, -.150), (.060, .236, -.150), (-.030, .262, -.120), (.030, .262, -.120), (-.066, .132, .060), (.066, .132, .060), (-.070, .250, .060), (.070, .250, .060), (-.040, .280, .050), (.040, .280, .050), (-.052, .150, .130), (.052, .150, .130), (-.056, .250, .130), (.056, .250, .130)),
      // A collar of fur, and the head that Rome has put on every coin.
      Hull(back, .012, (-.070, .176, .070), (.070, .176, .070), (-.080, .280, .070), (.080, .280, .070), (-.044, .346, .080), (.044, .346, .080), (-.054, .190, .154), (.054, .190, .154), (-.060, .320, .150), (.060, .320, .150)),
      Hull(fur, .010, (-.052, .258, .140), (.052, .258, .140), (-.060, .330, .140), (.060, .330, .140), (-.036, .366, .150), (.036, .366, .150), (-.044, .264, .200), (.044, .264, .200), (-.044, .338, .200), (.044, .338, .200)),
      Hull(Granite, .008, (-.034, .254, .190), (.034, .254, .190), (-.030, .306, .190), (.030, .306, .190), (-.022, .258, .284), (.022, .258, .284), (-.018, .290, .280), (.018, .290, .280)), Ball(.015, Ink, 8, 5).Move(0, .290, .286),
      Tube(Curve(3, (0, .238, -.146), (0, .250, -.214), (0, .180, -.262), (0, .110, -.250)), [.020, .026, .032, .037, .039, .037, .031, .022, .011, .002], back, 8), Tube([(-.020, .268, .262), (0, .262, .272), (.020, .268, .262)], [.003], Ink, 4));
    foreach (var s in _sides) {
      m.Add(Hull(back, .005, (s * .018, .356, .150), (s * .056, .346, .150), (s * .022, .350, .176), (s * .050, .344, .172), (s * .046, .416, .148)), Ball(.0125, Ink, 8, 5).Scale(1, 1.3, .7).Move(s * .034, .318, .201), Ball(.004, Snow.Edge, 5, 4).Move((s * .034) + .004, .325, .208), Cone(.006, .018, Cream, 4).Tip(180).Move(s * .020, .264, .262));
      foreach (var z in (double[])[-.118, .092]) {
        m.Add(Hull(fur, .008, (s * .022, .200, z - .036), (s * .066, .200, z - .034), (s * .022, .200, z + .034), (s * .066, .200, z + .032), (s * .030, .066, z - .014), (s * .058, .066, z - .014), (s * .030, .066, z + .016), (s * .058, .066, z + .016)));
        m.Add(Box(.040, .030, .060, back, .007).Move(s * .044, .042, z + .010));
      }
    }
    return m;
  }

  private static Mesh Rider() {
    V3 right = (-.168, .398, .058), left = (.088, .398, .072);
    return Mesh.Of(LongStand(.195, .285), Wolf(),
      Hull(Tint, .010, (-.082, .168, -.105), (.082, .168, -.105), (-.084, .168, .030), (.084, .168, .030), (-.052, .284, -.105), (.052, .284, -.105), (-.052, .294, .030), (.052, .294, .030)),
      Seated(Tint, Mud).Move(0, .290, -.040), Lathe(12, Snow, .005, (.060, .492), (.054, .520), (.050, .580)).Move(0, 0, -.040), Tail(.336, -.108, .80),
      Wing((-.078, .458, -.036), right, .032), Wing((.078, .458, -.036), left, .032), Spear(.62, .30).Tip(13).Roll(6).Move(right),
      Tube(Curve(3, left, (.066, .352, .110), (.056, .318, .146)), [.0048], Walnut, 4));
  }

  private static Mesh Swan() {
    var m = Mesh.Of(Hull(Snow, .016, (-.066, .120, -.160), (.066, .120, -.160), (-.080, .230, -.130), (.080, .230, -.130), (-.046, .290, -.080), (.046, .290, -.080), (-.074, .110, .060), (.074, .110, .060), (-.088, .220, .070), (.088, .220, .070), (-.050, .284, .060), (.050, .284, .060), (-.044, .150, .150), (.044, .150, .150), (-.046, .240, .146), (.046, .240, .146), (0, .250, -.230), (0, .200, -.215)));
    // A neck like a question that nobody dares to answer.
    var neck = Curve(5, (0, .220, .110), (0, .270, .186), (0, .350, .164), (0, .430, .150), (0, .462, .190));
    m.Add(Tube(neck, [.. neck.Select((_, i) => .060 - (Math.Min(i, 12) * .0022))], Snow, 10));
    for (var i = 5; i < 15; i += 2) m.Add(Torus(.052 - (i * .0010), .0105, i % 4 == 1 ? Steel : Steel.Light, 12, 5).Tip(i < 9 ? 6 + ((9 - i) * 6) : (i - 9) * -2).Move(neck[i]));
    m.Add(Ball(.054, Snow, 14, 9).Scale(.92, .95, 1.10).Move(0, .468, .206), Hull(Ink, .004, (-.030, .454, .236), (.030, .454, .236), (-.024, .484, .234), (.024, .484, .234), (0, .458, .264), (0, .482, .254)));
    m.Add(Hull(Pumpkin, .005, (-.022, .446, .250), (.022, .446, .250), (-.018, .472, .250), (.018, .472, .250), (-.017, .440, .310), (.017, .440, .310), (0, .452, .316), (0, .440, .318)));
    // The mask of a war horse, only that it's worn by somebody worse.
    m.Add(Hull(Steel, .007, (-.036, .486, .176), (.036, .486, .176), (-.034, .512, .196), (.034, .512, .196), (-.026, .496, .246), (.026, .496, .246), (-.018, .508, .238), (.018, .508, .238), (0, .522, .206)), Cone(.011, .060, Brass, 6).Tip(28).Move(0, .512, .214));
    foreach (var s in _sides) m.Add(Ball(.0095, Ink, 7, 5).Scale(.6, 1.3, 1).Move(s * .0465, .474, .228), Ball(.0034, Snow.Edge, 5, 4).Move(s * .0510, .480, .233));
    return m;
  }

  private static Mesh Knight() {
    var m = Mesh.Of(LongStand(.205, .300), Swan(),
      Hull(Cream, .008, (-.116, .040, -.180), (.116, .040, -.180), (-.110, .040, .130), (.110, .040, .130), (-.110, .090, -.176), (.110, .090, -.176), (-.105, .090, .126), (.105, .090, .126), (0, .040, .176), (0, .090, .172)),
      Hull(Tint, .010, (-.110, .088, -.176), (.110, .088, -.176), (-.105, .088, .126), (.105, .088, .126), (0, .088, .170), (-.092, .246, -.150), (.092, .246, -.150), (-.096, .250, .080), (.096, .250, .080), (-.056, .296, -.110), (.056, .296, -.110), (-.056, .296, .060), (.056, .296, .060), (0, .236, .162)));
    // Folded wings on both sides of the saddle.
    foreach (var s in _sides) for (var i = 0; i < 4; i++) m.Add(Plate(Petal(.074, .220 - (i * .030), .5), .022, i % 2 == 0 ? Snow : Snow.Shade, .007).Turn(90).Tip(-76 - (i * 7)).Roll(s * -4).Move(s * (.106 + (i * .004)), .206 + (i * .024), .050 - (i * .012)));
    m.Add(Tail(.216, -.190, .86), Seated(Steel, Walnut).Move(0, .302, -.050), Lathe(12, Snow, .005, (.060, .504), (.054, .532), (.050, .590)).Move(0, 0, -.050));
    foreach (var s in _sides) m.Add(Dome(.050, Steel, 10, 3).Roll(s * -58).Move(s * .078, .472, -.050));
    V3 right = (-.160, .400, .062), left = (.120, .394, .052);
    return m.Add(Wing((-.086, .468, -.046), right, .033), Wing((.086, .468, -.046), left, .033), Lance().Tip(24).Roll(5).Move(right), Heater().Turn(38).Move(.154, .388, .078));
  }

  private static Mesh Catapult() {
    var m = new Mesh();
    foreach (var s in _sides) {
      m.Add(Block(.036, .046, .47, Oak, .009).Move(s * .105, .118, 0));
      foreach (var z in (double[])[-.150, .150]) m.Add(Wheel(.082).Roll(s * -90).Move(s * .126, .082, z));
      m.Add(Tube((s * .100, .130, .125), (s * .092, .372, .010), .018, Oak, 6), Tube((s * .100, .130, -.095), (s * .092, .372, .010), .018, Oak, 6));
      // The shield of the legion hangs on both sides, wings and all.
      m.Add(Mesh.Of(Plate([(-.098, 0), (.098, 0), (.098, .128), (-.098, .128)], .020, Brass, .006), Plate([(-.086, .010), (.086, .010), (.086, .118), (-.086, .118)], .026, Tint, .004), Egg(.020).Move(0, .062, .014)).Turn(s * 90).Move(s * .134, .146, .010));
      foreach (var k in _sides) for (var i = 0; i < 2; i++) m.Add(Plate(Petal(.022, .062 - (i * .012)), .008, Gold, .002).Roll(k * -(56 + (i * 38))).Move(k * .018, .066 - (i * .012), .0135).Turn(s * 90).Move(s * .134, .146, .010));
    }
    foreach (var z in (double[])[-.195, .195]) m.Add(Block(.25, .040, .040, Walnut, .008).Move(0, .1165, z));
    m.Add(Peg(.017, .240, Walnut, .004, 8).Lift(-.120).Roll(90).Move(0, .372, .010));
    // What others would call a spoon is a nest, and nobody has asked whether they may.
    V3 low = (0, .200, .150), high = (0, .505, -.150);
    m.Add(Tube(low, high, .024, Birch, 7, .018), Nest(.074, 21).Tip(-32).Move(0, .522, -.162), Egg(.058).Tip(-32).Move(0, .568, -.188));
    m.Add(Tube((0, .470, -.120), (0, .140, -.185), .006, Cream, 4), Lathe(10, Straw, .005, (.054, .096), (.066, .160), (.062, .166)).Smooth(false).Move(-.030, 0, -.110));
    foreach (var (x, z, y) in ((double, double, double)[])[(-.054, -.098, .166), (-.012, -.124, .168), (-.030, -.090, .190)]) m.Add(Egg(.026).Move(x, y, z));
    // The one who may pull the lever today.
    m.Add(Block(.180, .016, .090, Oak.Light, .004).Move(0, .146, .150), Gosling(28).Move(.024, .154, .142), Tube((-.050, .150, .172), (-.066, .286, .196), .009, Walnut, 6), Ball(.017, Brass, 8, 5).Move(-.066, .290, .197));
    return m.Add(Flag(.36, .15, .095).Move(.105, .140, -.195));
  }

  // On the water ---------------------------------------------------------------------------------------------------------------------------

  /// <summary>Half of a goose, from the belt up: the rest is behind the rail.</summary>
  private static Mesh Crew(double k, Paint? cloth = null) => Mesh.Of(Body(cloth ?? Tint, Mud).Lift(-.044).Scale(k), Wing(((-.10 * k), .270 * k, 0), (-.116 * k, .176 * k, .108 * k), .036 * k), Wing(((.10 * k), .270 * k, 0), (.116 * k, .176 * k, .108 * k), .036 * k));

  private static Mesh Amphora() => Mesh.Of(Lathe(10, Terracotta, .006, (.016, -.240), (.040, -.190), (.062, -.080), (.064, .040), (.044, .130, Terracotta.Light), (.026, .160, Terracotta), (.026, .196), (.038, .204), (.038, .220)));

  private static Mesh Raft() {
    var m = new Mesh();
    // Empty since last night: they float better that way.
    foreach (var x in (double[])[-.126, 0, .126]) {
      var jar = Amphora();
      foreach (var s in _sides) jar.Add(Tube(Curve(2, (s * .026, .190, 0), (s * .062, .170, 0), (s * .052, .104, 0)), [.009], Terracotta.Shade, 5));
      m.Add(jar.Turn(90).Tip(x == 0 ? 90 : -90).Move(x, .010, x == 0 ? .010 : -.006));
    }
    foreach (var z in (double[])[-.110, .075]) m.Add(Block(.390, .024, .040, Walnut, .007).Move(0, .076, z), Tube([(-.196, .060, z), (-.200, .000, z), (-.120, -.048, z)], [.008], Cream.Shade, 5), Tube([(.196, .060, z), (.200, .000, z), (.120, -.048, z)], [.008], Cream.Shade, 5));
    m.Add(Mast(.54).Move(0, .064, -.130), Yard(.34).Move(0, .560, -.120));
    // Somebody's toga, on pegs. He'll look for it tomorrow.
    m.Add(Sail(.30, .290, .055, Tint, (_, v) => v is < .10).Move(0, .262, -.112));
    foreach (var x in (double[])[-.105, 0, .105]) m.Add(Box(.012, .034, .032, Birch, .002).Move(x, .538, -.112));
    m.Add(Block(.200, .014, .170, Oak, .004).Move(0, .094, .060), Crew(.76).Move(0, .098, .070));
    return m.Add(Mesh.Of(Peg(.011, .40, Birch, 0, 6), Plate([(-.018, 0), (.018, 0), (.034, -.055), (.024, -.115), (-.024, -.115), (-.034, -.055)], .018, Birch, .006)).Roll(-34).Tip(8).Move(-.250, .060, .170), Pennant(.12, .07).Move(.006, .580, -.130));
  }

  /// <summary>Carved at the bow like others carve dragons.</summary>
  private static Mesh Prow(double k, Paint white, Paint beak, double open = 0) {
    var path = Curve(5, (0, 0, 0), (0, .110, .060), (0, .200, .020), (0, .270, .020), (0, .304, .062));
    var m = Mesh.Of(Tube(path, [.. path.Select((_, i) => .048 - (Math.Min(i, 14) * .0013))], white, 9), Ball(.050, white, 12, 8).Scale(.94, .96, 1.12).Move(0, .308, .078), Beak(open).Scale(.62).Tip(6).Move(0, .302, .126));
    foreach (var s in _sides) m.Add(Ball(.0085, Ink, 7, 5).Scale(.7, 1.4, 1).Move(s * .040, .320, .104), Ball(.003, Snow.Edge, 5, 4).Move(s * .0450, .326, .109));
    return m.Scale(k);
  }

  private static Mesh Scout() {
    var m = Boat(.52, .118, .096, Oak, Tint, .05, .04).Add(Prow(.94, Cream.Light, Pumpkin).Move(0, .080, .190));
    foreach (var a in (double[])[-24, 0, 24]) m.Add(Plate(Petal(.062, .150), a == 0 ? .025 : .022, a == 0 ? Cream.Light : Cream, .007).Roll(a).Tip(-34).Move(0, .112, -.232));
    m.Add(Mast(.60).Move(0, .08, -.070));
    var sail = Mesh.Of(Plate([(.020, .010), (.300, .055), (.190, .235), (.020, .470)], .018, Tint, .006), Plate([(.055, .085), (.262, .098), (.205, .190), (.058, .182)], .026, Cream, .004));
    m.Add(sail.Turn(62).Move(0, .150, -.070).Wind(p => .18), Tube((0, .162, -.070), (.1471, .205, -.3466), .0115, Walnut, 6));
    m.Add(Lathe(9, Walnut, .004, (.030, 0), (.046, .040), (.036, .042)).Move(0, .560, -.070), Pennant(.16, .075).Turn(35).Move(.0, .675, -.070));
    return m.Add(Crew(.62).Move(0, .086, .070));
  }

  private static Mesh Oars(int pairs, double from, double step, double wide, double reach = .145) {
    var m = new Mesh();
    for (var i = 0; i < pairs; i++) foreach (var s in _sides) m.Add(Tube((s * wide, .078, from + (i * step)), (s * (wide + reach), -.028, from - .038 + (i * step)), .0075, Birch, 5), Block(.056, .010, .032, Birch, .003).Roll(s * -36).Move(s * (wide + reach + .016), -.036, from - .042 + (i * step)));
    return m;
  }

  private static Mesh Rammer() {
    var m = Boat(.66, .140, .110, Walnut, Tint, .13, .13);
    // The only bronze beak in the fleet, and it's open.
    m.Add(Hull(Brass, .009, (-.058, .030, .250), (.058, .030, .250), (-.040, .104, .262), (.040, .104, .262), (-.046, .034, .380), (.046, .034, .380), (-.024, .066, .386), (.024, .066, .386), (0, .034, .452), (0, .046, .446)));
    m.Add(Hull(Brass.Shade, .008, (-.050, -.020, .250), (.050, -.020, .250), (-.046, .024, .250), (.046, .024, .250), (-.036, -.012, .360), (.036, -.012, .360), (-.034, .008, .362), (.034, .008, .362), (0, -.012, .410), (0, .000, .408)), Hull(Crimson.Shade, .003, (-.036, .012, .270), (.036, .012, .270), (-.036, .036, .270), (.036, .036, .270), (0, .014, .370), (0, .030, .376)));
    foreach (var s in _sides) {
      m.Add(Ball(.0075, Ink, 6, 4).Move(s * .020, .072, .380));
      // Eyes, so that the ship can see where it's going. It never looks where it was.
      m.Add(Lathe(12, Cream, .003, (.032, 0), (.029, .010)).Smooth(false).Roll(s * -90).Turn(s * -34).Move(s * .092, .110, .222), Ball(.016, Ink, 9, 6).Scale(.5, 1.2, 1).Turn(s * -34).Move(s * .103, .110, .230), Block(.012, .014, .076, Walnut.Shade, .003).Tip(16).Turn(s * -34).Move(s * .100, .148, .228));
      for (var i = 0; i < 4; i++) m.Add(Lathe(10, i % 2 == 0 ? Tint : Cream, .005, (.041, 0), (.036, .016)).Roll(s * -90).Move(s * (.139 - (.030 * Math.Pow(((-.205 + (i * .098)) + .02) / .3, 2))), .118, -.205 + (i * .098)));
    }
    m.Add(Oars(3, -.156, .098, .118), Mast(.58, .018).Move(0, .09, -.090), Yard(.40).Move(0, .600, -.076), Sail(.38, .330, .080, Tint, (u, _) => Math.Abs(u) is > .24 and < .55).Move(0, .270, -.068), Pennant(.17, .08).Move(.006, .680, -.090));
    foreach (var a in (double[])[-24, 0, 24]) m.Add(Plate(Petal(.070, .170), a == 0 ? .027 : .024, a == 0 ? Tint.Light : Tint, .008).Roll(a).Tip(-22).Move(0, .200, -.300));
    return m.Add(Crew(.64).Move(0, .100, .140));
  }

  private static Mesh Bomber() {
    var m = Boat(.62, .182, .118, Oak, Tint, .06, .06);
    // The whole deck is a nest, and whoever comes close gets to know why.
    m.Add(Torus(.166, .046, Straw, 18, 6).Whittle(.010, 31).Scale(1, 1, 1.42).Move(0, .144, .010), Torus(.140, .032, Straw.Shade, 16, 5).Whittle(.008, 32).Scale(.98, 1, 1.42).Move(0, .176, .010));
    m.Add(Lathe(14, Walnut, .007, (.108, 0), (.100, .030)).Move(0, .128, .085));
    m.Add(Lathe(12, Brass, .008, (.052, -.05, Brass), (.068, 0, Brass), (.058, .090, Brass.Light), (.060, .112, Brass), (.066, .185, Brass.Light), (.072, .200, Brass), (.072, .225, Ink), (.050, .223, Ink), (.048, .170, Ink)).Tip(38).Move(0, .200, .060), Egg(.045).Tip(38).Move(0, .372, .194));
    foreach (var s in _sides) m.Add(Hull(Walnut, .007, (s * .060, .150, .020), (s * .060, .150, .135), (s * .084, .150, .020), (s * .084, .150, .135), (s * .060, .250, .060), (s * .084, .250, .060), (s * .060, .250, .095), (s * .084, .250, .095)));
    foreach (var (x, y, z) in ((double, double, double)[])[(-.108, .212, -.020), (-.104, .210, -.090), (-.060, .210, -.120), (-.092, .250, -.066)]) m.Add(Egg(.034).Tip(16).Move(x, y, z));
    m.Add(Mast(.56, .017).Move(0, .11, -.280), Yard(.34).Move(0, .605, -.267), Sail(.32, .290, .040, Tint, (_, v) => v is > .36 and < .62).Move(0, .315, -.260), Pennant(.15, .075).Move(.006, .665, -.280));
    return m.Add(Crew(.66).Move(.082, .136, -.070));
  }

  private static Mesh Juggernaut() {
    var m = Boat(.80, .215, .180, Walnut, Tint, .09, .10);
    m.Add(Hull(Brass, .013, (-.075, -.03, .305), (.075, -.03, .305), (-.066, .105, .320), (.066, .105, .320), (0, .035, .530), (0, -.015, .500), (0, .090, .490)));
    // The one at the bow wears a crown, and is of the opinion that this is still too modest.
    m.Add(Prow(1.36, Cream.Light, Pumpkin, 22).Move(0, .130, .300), Lathe(10, Gold, .005, (.046, 0), (.054, .034)).Smooth(false).Move(0, .604, .408));
    for (var i = 0; i < 5; i++) m.Add(Cone(.014, .040, Gold, 5).Move(Math.Sin(i * Math.Tau / 5) * .044, .632, .408 + (Math.Cos(i * Math.Tau / 5) * .044)));
    foreach (var s in _sides) {
      for (var i = 0; i < 5; i++) m.Add(Lathe(12, i % 2 == 0 ? Tint : Cream, .006, (.050, 0, Brass), (.048, .016), (.012, .024, Brass), (0, .026)).Roll(s * -90).Move(s * (.214 - (.05 * Math.Pow(((-.250 + (i * .112)) + .02) / .42, 2))), .158, -.250 + (i * .112)));
      m.Add(Flag(.30, .16, .10).Move(s * .150, .200, -.400));
    }
    m.Add(Oars(5, -.262, .112, .180, .125));
    // A temple at the stern, because one never knows.
    m.Add(Box(.300, .030, .240, Granite, .008).Move(0, .194, -.300), Box(.180, .150, .140, Cream, .006).Move(0, .220, -.320), Arch(.056, .110, Walnut, Granite).Move(0, .222, -.246));
    foreach (var x in (double[])[-.120, -.060, .060, .120]) foreach (var z in (double[])[-.205, -.395]) m.Add(Lathe(8, Cream.Light, .002, (.015, .222), (.012, .366), (.018, .378)).Move(x, 0, z));
    m.Add(Box(.300, .022, .240, Cream, .006).Move(0, .376, -.300), Gable(.322, .092, .262, Tint, .011).Move(0, .398, -.300), Egg(.022).Move(0, .430, -.171), Nest(.050, 44).Move(0, .496, -.300), Egg(.042).Move(0, .536, -.300));
    m.Add(Mast(.54, .024).Move(0, .16, .000), Yard(.48, .014).Move(0, .640, .020), Sail(.45, .310, .095, Tint, (u, _) => Math.Abs(u) < .22).Move(0, .325, .030), Mast(.36, .018).Move(0, .17, .200), Yard(.30, .011).Move(0, .500, .215), Sail(.27, .210, .058, Cream).Move(0, .285, .222));
    return m.Add(Pennant(.18, .09).Move(.006, .695, .000), Pennant(.15, .075).Move(.006, .540, .200));
  }

  /// <summary>A helmet that somebody won't need for a while. It holds two, if one of them sits on the other.</summary>
  private static Mesh Dinghy() {
    var m = Mesh.Of(Lathe(18, Brass, .006, (.040, -.070), (.110, -.046), (.150, .010), (.162, .062, Brass.Light), (.186, .068, Brass), (.188, .084, Brass), (.160, .086, Brass.Shade), (.146, .040, Mud), (0, .020, Mud)).Scale(1, 1, 1.12));
    // Its crest does for a sail.
    var crest = new List<(double, double)>();
    for (var i = 0; i <= 10; i++) crest.Add((Math.Cos(Math.PI * i / 10) * .150, Math.Sin(Math.PI * i / 10) * .230));
    for (var i = 10; i >= 0; i--) crest.Add((Math.Cos(Math.PI * i / 10) * .092, .02 + (Math.Sin(Math.PI * i / 10) * .130)));
    m.Add(Plate([.. crest], .044, Tint, .012).Move(0, .066, -.128), Block(.220, .018, .055, Birch, .005).Move(0, .082, .080));
    m.Add(Hooded(Basalt).Lift(-.04).Scale(.66).Move(0, .058, -.020), Beak(4).Scale(.40).Tip(-8).Move(0, .345, .064));
    foreach (var s in _sides) {
      m.Add(Arm((s * .072, .222, -.006), (s * .112, .160, .070), Basalt.Shade, .026).Repaint((_, _, p) => p.Ramp == Birch.Ramp ? Snow with { Step = p.Step } : p));
      // Spoons. The kitchen has been told that it's for Rome.
      m.Add(Tube((s * .074, .170, .058), (s * .292, -.012, .126), .0085, Birch, 6), Ball(.036, Birch, 9, 6).Scale(.62, .34, 1).Roll(s * -40).Turn(s * 18).Move(s * .312, -.030, .132));
    }
    return m;
  }

  private static Mesh Pirate() {
    // Every family has one.
    var m = Boat(.56, .150, .110, Ink, Tint, .02, .05).Add(Prow(1.16, Ink.Light, Crimson).Repaint((_, _, p) => p.Ramp == Pumpkin.Ramp ? Crimson with { Step = p.Step } : p).Move(0, .070, .200));
    // A patch, although both eyes are fine.
    m.Add(Lathe(10, Tint, .003, (.020, 0), (.018, .008)).Smooth(false).Roll(-90).Turn(-24).Move(.0415, .440, .318), Torus(.056, .0055, Tint, 14, 4).Tip(58).Move(0, .438, .286));
    foreach (var s in _sides) for (var i = 0; i < 4; i++) m.Add(Plate(Petal(.086, .250 - (i * .036), .5), .022, i % 2 == 0 ? Ink : Ink.Light, .007).Turn(90).Tip(-64 - (i * 9)).Roll(s * -14).Move(s * (.128 + (i * .006)), .110 + (i * .022), .080 - (i * .026)));
    foreach (var a in (double[])[-26, 0, 26]) m.Add(Plate(Petal(.070, .150), a == 0 ? .025 : .022, a == 0 ? Tint : Ink.Light, .007).Roll(a).Tip(-44).Move(0, .130, -.240));
    m.Add(Mast(.58, .017).Move(0, .09, -.120), Yard(.38).Move(0, .600, -.106), Sail(.36, .320, .075, Ink).Move(0, .275, -.100));
    m.Add(Plate([(-.085, 0), (-.045, .036), (0, .048), (.045, .036), (.085, 0), (.045, -.036), (0, -.048), (-.045, -.036)], .016, Tint, .005).Move(0, .195, 0).OnSail(.36, .320, .075).Move(0, .275, -.100), Plate(Circle(.024, 8), .018, Ink, .004).Move(0, .195, .004).OnSail(.36, .320, .075).Move(0, .275, -.100));
    foreach (var x in (double[])[-.13, -.055, .035, .115]) m.Add(Hull(Ink, .003, (x - .034, .280, -.076), (x + .034, .280, -.076), (x, .215, -.082), (x - .03, .285, -.090), (x + .03, .285, -.090)));
    return m.Add(Hooded(Basalt).Lift(-.04).Scale(.60).Move(0, .100, .106), Beak(4).Scale(.37).Tip(-8).Move(0, .362, .182), Pennant(.17, .085).Move(.006, .680, -.120));
  }

  /// <summary>Somebody who has retired twice, and now travels. In sandals.</summary>
  private static Mesh Explorer() {
    var m = Mesh.Of(Body(Sand, Walnut, .94), Torus(.070, .024, Tint, 14, 6).Lift(.368), Plate([(0, 0), (.036, .004), (.050, -.130), (.006, -.120)], .016, Tint, .005).Turn(-20).Move(.040, .366, .066).Wind(p => Math.Clamp((.37 - p.Y) * 5, 0, 1)));
    foreach (var s in _sides) m.Add(Peg(.016, .060, Pumpkin.Shade, 0, 7).Move(s * .054, .016, .044), Foot().Scale(1.1).Turn(s * 10).Move(s * .058, .010, .060), Block(.074, .012, .118, Walnut, .003).Turn(s * 10).Move(s * .060, .006, .072), Tube(Curve(2, ((s * .058) - .034, .010, .082), (s * .060, .032, .088), ((s * .058) + .036, .010, .080)), [.006], Mud, 5));
    V3 right = (-.180, .240, .118), left = (.150, .286, .120);
    m.Add(Wing((-.100, .312, 0), right, .034), Wing((.100, .312, 0), left, .034), Staff(.60, .225).Tip(-6).Roll(6).Move(right + new V3(-.004, .004, .004)));
    // Bread, wrapped in a flag that he once served under.
    m.Add(Rock(.066, .058, .058, 18, 6, Tint, .006).Move(-.222, .610, .072), Hull(Tint.Light, .004, (-.232, .656, .072), (-.212, .656, .072), (-.262, .706, .062), (-.244, .690, .084), (-.186, .704, .076), (-.206, .690, .060)));
    // Somebody who didn't want to walk.
    m.Add(Lathe(10, Straw, .006, (.062, .092), (.082, .190), (.078, .200)).Smooth(false).Move(0, 0, -.150), Torus(.080, .010, Straw.Shade, 12, 5).Move(0, .200, -.150), Gosling(-150, false).Scale(.96).Move(0, .130, -.150));
    foreach (var s in _sides) m.Add(Tube(Curve(3, (s * .062, .205, -.122), (s * .080, .322, -.066), (s * .080, .330, .052), (s * .062, .206, .104)), [.010], Mud, 5));
    var hat = Mesh.Of(Lathe(16, Straw, .006, (.196, -.012), (.200, 0), (.106, .024, Tint), (.104, .046, Straw), (.090, .084), (.050, .104), (0, .108)).Tip(-18).Move(_center).Move(0, .066, -.020));
    return m.Add(Face(8, 4).Add(hat).Tip(-14).Move(0, .438, 0));
  }

  public override IEnumerable<Figure> Cast() => [
    new("warrior", Warrior(), _collar), new("archer", Archer(), _collar), new("defender", Defender(), _collar), new("swordsman", Swordsman(), _collar), new("mind_bender", MindBender()), new("cloak", Cloak()), new("dagger", Thief()),
    new("giant", Giant(), (0, .616, .014), 1.36), new("rider", Rider(), (0, .548, -.040), .90), new("knight", Knight(), (0, .560, -.050), .90), new("catapult", Catapult()),
    new("raft", Raft(), (0, .400, .070), .78), new("scout", Scout(), (0, .332, .070), .64), new("rammer", Rammer(), (0, .352, .140), .66), new("bomber", Bomber(), (.082, .396, -.100), .68), new("juggernaut", Juggernaut()), new("dinghy", Dinghy()), new("pirate", Pirate()),
    new("explorer", Explorer()),
  ];

  // Where they live ------------------------------------------------------------------------------------------------------------------------

  private static Mesh Arch(double w, double h, Paint fill, Paint frame) => Cities.Arch(w, h, fill, frame);

  public override Mesh Hall() {
    // The temple of Juno Moneta, she who warns. The staff does the warning.
    var m = Mesh.Of(Box(.400, .024, .400, Granite, .008), Box(.360, .022, .360, Cream, .007).Lift(.024), Box(.236, .220, .236, Cream, .010).Move(-.020, .046, -.020));
    foreach (var i in (double[])[-.130, -.044, .044, .130]) foreach (var turned in (bool[])[false, true]) m.Add(Lathe(9, Cream.Light, .002, (.021, .046, Gold), (.018, .056, Cream.Light), (.015, .240, Gold), (.022, .254)).Move(turned ? .140 : i, 0, turned ? i : .140));
    m.Add(Box(.344, .030, .344, Cream, .008).Lift(.254), Box(.354, .010, .354, Gold, .003).Lift(.281), Gable(.376, .104, .364, Tint, .013).Lift(.288), Block(.384, .015, .026, Tint.Shade, .004).Lift(.392));
    m.Add(Arch(.080, .150, GlowWindow, Granite).Move(-.020, .046, .100), Arch(.080, .150, GlowWindow, Granite).Turn(90).Move(.100, .046, -.020));
    // On the gable, where others have a god, there's an egg between two wings.
    foreach (var turned in (double[])[0]) {
      m.Add(Egg(.026).Scale(1, 1, .6).Move(0, .322, .177).Turn(turned));
      foreach (var s in _sides) for (var i = 0; i < 2; i++) m.Add(Plate(Petal(.022, .072 - (i * .014)), .010, Gold, .003).Roll(s * -(62 + (i * 24))).Move(s * .020, .322 - (i * .006), .177).Turn(turned));
    }
    // And on top is what it's all about.
    m.Add(Nest(.092, 7).Move(0, .414, 0), Egg(.072).Move(0, .486, 0));
    // One of the guards. It isn't a statue, it's just very patient.
    m.Add(Box(.064, .040, .064, Granite, .006).Move(.150, .046, .150));
    return m.Add(Prow(.58, Snow, Pumpkin, 10).Turn(45).Move(.138, .096, .138), Ball(.038, Snow, 10, 7).Scale(1, .9, 1.3).Turn(45).Move(.134, .108, .134));
  }

  public override Mesh House() {
    // Built by people, for people. The people have moved out.
    var m = Mesh.Of(Box(.230, .020, .230, Granite, .006), Box(.176, .130, .176, Cream, .009).Lift(.020), Pyramid(.240, .084, .240, Tint, .010, .026).Lift(.148), Block(.250, .012, .250, Tint.Shade, .004).Lift(.150));
    foreach (var turned in (double[])[0, 90]) {
      m.Add(Lathe(12, Granite, 0, (.040, 0), (.040, .008)).Tip(90).Move(0, .094, .0875).Turn(turned), Lathe(12, turned == 0 ? Ink.Shade : GlowWindow, 0, (.030, 0), (.030, .012)).Tip(90).Move(0, .094, .0875).Turn(turned));
      m.Add(Peg(.006, .034, Walnut, 0, 5).Tip(90).Move(0, .046, .084).Turn(turned));
    }
    // The landlady.
    m.Add(Ball(.024, Snow, 9, 6).Move(0, .096, .089), Hull(Pumpkin, .002, (-.009, .094, .107), (.009, .094, .107), (0, .102, .107), (-.007, .091, .124), (.007, .091, .124), (0, .096, .126), (0, .088, .109)));
    foreach (var s in _sides) m.Add(Ball(.0044, Ink, 5, 4).Move(s * .011, .104, .1085));
    return m.Add(Egg(.018).Move(0, .236, 0));
  }
}
