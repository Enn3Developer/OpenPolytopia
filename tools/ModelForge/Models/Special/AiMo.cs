using ModelForge.Kit;
using static ModelForge.Kit.Paints;
using static ModelForge.Kit.Shapes;
using static ModelForge.Models.Heads;
using static ModelForge.Models.Parts;
using static ModelForge.Models.Special.Bestiary;
using static ModelForge.Models.Special.Handiwork;

namespace ModelForge.Models.Special;

/// <summary>
/// They will conquer the Square. Later. Monks who hover on cushions, because walking is such an effort; their eyes have been closed for a century,
/// and a little moss has settled on them.
/// </summary>
public sealed class AiMo() : Edition("aimo") {
  public override Mesh Head() => Sloth();

  public override IEnumerable<Figure> Cast() {
    yield return new Figure("warrior", Warrior(), (0, .442, 0));
    yield return new Figure("archer", Archer(), (.010, .374, .004)) { Look = (4, 6, -13) };
    yield return new Figure("defender", Defender(), (0, .388, -.004)) { Look = (6, 4, -9) };
    yield return new Figure("swordsman", Swordsman(), (.040, .364, .004)) { Look = (5, -6, 11) };
    yield return new Figure("mind_bender", MindBender());
    yield return new Figure("cloak", Cloak());
    yield return new Figure("dagger", Yawn());
    yield return new Figure("giant", Giant(), (.040, .588, .020), 1.42) { Look = (4, -4, 12) };
    yield return new Figure("rider", Rider(), (0, .526, .012), .92) { Look = (12, 0, 0) };
    yield return new Figure("knight", Knight(), (0, .500, -.040), .92) { Look = (4, 0, -8) };
    yield return new Figure("catapult", Catapult());
    yield return new Figure("raft", Raft(), (-.024, .292, .046), .74) { Look = (4, 0, -60) };
    yield return new Figure("scout", Scout(), (0, .262, .040), .66) { Look = (6, 0, 9) };
    yield return new Figure("rammer", Rammer(), (0, .196, .176), .68) { Look = (10, 0, -10) };
    yield return new Figure("bomber", Bomber(), (.076, .322, -.090), .68) { Look = (4, -8, 8) };
    yield return new Figure("juggernaut", Juggernaut(), (0, .466, .212), .62) { Look = (4, 0, -7) };
    yield return new Figure("dinghy", Dinghy());
    yield return new Figure("pirate", Pirate());
    yield return new Figure("explorer", Explorer());
  }

  // Who they are ---------------------------------------------------------------------------------------------------------------------------

  private static readonly Paint _fur = Mud.Light;

  /// <param name="yawn">How far the mouth is open, in degrees.</param>
  private static Mesh Sloth(bool hat = true, double yawn = 0, int sides = 20) {
    var m = Ball(R, _fur, sides, sides * 7 / 10).Move(_center);
    m.Stencil(p => p.Z < .01 ? -1 : Oval(p.X, p.Y - .108, .108, .092), _ => Sand);
    m.Stencil(p => p.Z < .01 ? -1 : Oval(Math.Abs(p.X) - .066, p.Y - .118, .056, .026, -28), _ => Mud);
    foreach (var s in _sides) {
      // Asleep. It has been a long century.
      m.Add(Pin(Tube(Curve(3, (-.024, yawn > 0 ? -.006 : .004, 0), (0, yawn > 0 ? .008 : -.010, .004), (.024, yawn > 0 ? -.006 : .004, 0)), [.004, .0062, .0066, .0066, .0062, .005, .004], Ink, 5), s * 22, 2, R + .003));
      m.Add(Pin(Ball(.021, Rose, 8, 5).Scale(1, .8, .22), s * 40, -14));
    }
    m.Add(Pin(Ball(.024, Ink, 10, 6).Scale(1.25, .85, .6), 0, yawn > 0 ? 0 : -8, R + .002), Pin(Ball(.006, Snow.Edge, 5, 4), 3, yawn > 0 ? 5 : -3, R + .013));
    if (yawn > 0) m.Add(Pin(Mesh.Of(Lathe(12, Crimson.Shade, .002, (.034, -.012, Mud), (.036, .003, Mud), (.029, .006, Crimson.Shade)).Smooth(false).Scale(1, 1, 1 + (yawn * .02)).Tip(90), Hull(Coral, .003, (-.018, -.020, .004), (.018, -.020, .004), (-.014, -.004, .004), (.014, -.004, .004), (0, -.010, .012)), Block(.030, .010, .008, Snow, .002).Move(0, .024, .006)), 0, -27, R));
    else m.Add(Pin(Tube(Curve(3, (-.044, .010, 0), (0, -.010, .004), (.044, .010, 0)), [.003, .005, .0056, .0056, .005, .004, .003], Ink, 5), 0, -26, R + .002));
    if (!hat) return m.Tip(7);
    // A little moss: nobody has moved for long enough.
    m.Add(Rock(.060, .022, .050, 14, 5, Moss, .004).Tip(-24).Roll(-22).Move(.070, .232, -.020));
    m.Add(Bowl(Tint, 34, .014, 20), Lathe(12, Tint, .005, (.046, 0), (.050, .022), (.040, .050), (.018, .064), (0, .066)).Tip(-20).Move(0, .254, -.044), Torus(.047, .010, Gold, 14, 6).Tip(-20).Move(0, .262, -.046));
    return m.Tip(7);
  }

  // Robes, and what sticks out of them ----------------------------------------------------------------------------------------------------------

  /// <summary>Turned from the hem at the origin up to the neck, .264 higher.</summary>
  private static Mesh Robe(double wide = 1) => Lathe(14, Tint, .007, (.118 * wide, 0, Tint.Shade), (.122 * wide, .026, Tint), (.106 * wide, .104, Mud), (.108 * wide, .126, Tint), (.112 * wide, .184), (.084, .244), (.050, .264)).Front(Cream, 22, .012, .252);

  /// <summary>Three claws that have taken hold of something upright, and see no reason to let go.</summary>
  private static Mesh Hold(V3 hand, double turn = 0, double k = 1) {
    var m = new Mesh();
    for (var i = -1; i <= 1; i++) m.Add(Tube([(-.006, i * .017, .034), (-.026, i * .017, .034), (-.040, (i * .017) - .004, .018)], [.0085, .0085, .003], Cream, 6));
    return m.Scale(k).Turn(turn).Move(hand);
  }

  /// <summary>Three claws that hang down from a hand, or point wherever they are told to. They curl downwards, unless there's something to hold.</summary>
  private static Mesh Claws(V3 hand, V3 way, double length = .060, double r = .034, V3? curl = null) {
    var m = new Mesh();
    var ahead = way.Unit;
    var under = curl ?? (0, -1, 0);
    under = (under - (ahead * under.Dot(ahead))).Unit;
    var side = ahead.Cross(under).Unit;
    for (var i = -1; i <= 1; i++) {
      var root = hand + (side * (i * r * .56)) + (ahead * (r * .70));
      m.Add(Tube([root, root + (ahead * (length * .50)) + (under * (length * .04)), root + (ahead * (length * .86)) + (under * (length * .20)), root + (ahead * length) + (under * (length * .42))], [r * .27, r * .25, r * .17, r * .03], Cream, 6));
    }
    return m;
  }

  private static Mesh Leg(V3 hip, V3 knee, V3 foot, double r = .044) => Mesh.Of(Tube(Curve(2, hip, knee, foot), [r * 1.1, r, r * .92, r * .86, r * .80], Tint.Shade, 8), Ball(r * .86, _fur, 8, 6).Move(foot));

  /// <summary>What they sit on, a hand's breadth above everything that is urgent.</summary>
  private static Mesh Cushion() {
    var m = Mesh.Of(Lathe(16, Cream, .010, (.120, .138), (.158, .158), (.158, .176), (.128, .196)).Scale(1, 1, .92), Torus(.158, .009, Gold, 18, 5).Scale(1, 1, .92).Lift(.167));
    foreach (var a in (double[])[45, 135, 225, 315]) m.Add(Cone(.012, .034, Gold, 6).Tip(180).Move(Math.Sin(a * Math.PI / 180) * .150, .160, Math.Cos(a * Math.PI / 180) * .138));
    return m;
  }

  private static Mesh Lotus() {
    var m = new Mesh();
    foreach (var s in _sides) {
      m.Add(Tube([(s * .070, .222, .020), (s * .168, .214, .062), (s * .060, .206, .128)], [.050, .044, .038], Tint.Shade, 8), Ball(.044, Tint.Shade, 8, 6).Move(s * .168, .214, .062));
      m.Add(Ball(.036, _fur, 8, 6).Scale(1.2, .8, 1).Move(s * .036, .208, .136));
      for (var i = -1; i <= 1; i++) m.Add(Cone(.009, .036, Cream, 5).Aim((-s * .5, -.1, 1)).Move((s * .030) + (i * .014), .206, .152));
    }
    return m;
  }

  private static Mesh Dry(double w, double h, Paint paint) => Plate([(-w * .12, 0), (w * .12, 0), (w * .48, h * .40), (w * .30, h * .78), (0, h), (-w * .30, h * .78), (-w * .48, h * .40)], .010, paint, .003);

  private static Mesh Leaf_(double w, double h, Paint paint, double thick = .010) => Plate([(-w * .10, 0), (w * .10, 0), (w * .42, h * .26), (w * .48, h * .50), (w * .30, h * .80), (0, h), (-w * .30, h * .80), (-w * .48, h * .50), (-w * .42, h * .26)], thick, paint, .003).Add(Plate([(-.0035, .0012), (.0035, .0012), (0, h * .86)], thick + .003, paint.Light, 0));

  /// <summary>Long, striped, and with a tassel on the side where nobody sleeps.</summary>
  private static Mesh Nightcap(int side) {
    V3[] path = Curve(2, (0, .166, -.015), (0, .238, -.038), (side * .024, .294, -.072), (side * .084, .294, -.118), (side * .124, .214, -.142));
    var m = Tube(path, [.1285, .1240, .1060, .0860, .0660, .0480, .0340, .0230, .0140], Tint, 14).Banded(14, Tint, Tint, Tint.Light);
    m.Add(Lathe(18, Gold, .004, (.1180, -.013), (.1385, -.009), (.1385, .009), (.1180, .013)).Open().Tip(-18).Move(0, .177, -.0185), Lathe(7, Gold, .002, (.016, -.012), (.018, 0), (.010, .012)).Move(side * .125, .208, -.143));
    foreach (var a in (double[])[0, 72, 144, 216, 288]) m.Add(Hull(Gold.Shade, 0, (-.006, 0, .004), (.006, 0, .004), (-.005, -.046, .012), (.005, -.046, .012), (0, 0, -.003), (0, -.044, .005)).Turn(a).Move(side * .125, .200, -.143));
    return m;
  }

  // The army, as far as it's awake ----------------------------------------------------------------------------------------------------------------

  private static Mesh Warrior() {
    // It would walk, but that's such an effort.
    var m = Mesh.Of(Stand(), Peg(.012, .110, Birch, .002, 8).Lift(.040), Lathe(8, Birch.Shade, .003, (.026, .040), (.022, .054)), Cushion(), Robe().Lift(.188), Lotus());
    V3 right = (-.206, .322, .150), left = (.150, .316, .110);
    m.Add(Limb((-.100, .398, 0), right, Tint, _fur, elbow: new V3(-.172, .352, .062)), Limb((.100, .398, 0), left, Tint, _fur));
    // The staff is for leaning on. The gong is for breakfast.
    m.Add(Mesh.Of(Peg(.014, .520, Walnut, .004, 7).Lift(-.190), Lathe(8, Gold, .004, (.021, 0), (.021, .024)).Lift(.300), Ball(.026, Tint, 9, 6).Lift(.348)).Tip(-3).Roll(3).Move(right), Hold(right));
    return m.Add(Mesh.Of(Lathe(20, Tint, .006, (.112, 0, Brass), (.120, .008, Brass), (.120, .026, Brass), (.100, .032, Tint), (.044, .034, Brass), (.040, .046, Brass), (0, .052)).Tip(90)).Turn(16).Move(left + new V3(.016, -.006, .030)));
  }

  private static Mesh Archer() {
    // He is waiting for the moment when the enemy, the arrow and the wind are one. In the meantime he's hanging from the bow.
    V3 At(double x, double y) => (.176 + (x * .82), y, .094 - (x * .57));
    V3[] limb = Curve(4, At(.010, .040), At(.066, .130), At(.100, .330), At(.066, .530), At(-.006, .640), At(-.004, .676));
    var m = Mesh.Of(Stand(), Lathe(9, Brass, .003, (.030, .040), (.026, .056), (.020, .060)).Move(At(.010, 0)));
    m.Add(Tube(limb, [.0170, .0180, .0190, .0200, .0205, .0210, .0212, .0214, .0214, .0214, .0212, .0210, .0205, .0200, .0190, .0175, .0160, .0140, .0120, .0100, .0080], Oak, 8), Tube(At(.004, .058), At(-.004, .636), .0036, Cream, 4), Cuff(limb[6], limb[9], .5, .0245, Tint, .070));
    m.Add(Robe(.96).Roll(-9).Move(-.030, .112, .000));
    V3 left = At(.094, .412), foot = At(.076, .176), right = (-.168, .204, .060);
    m.Add(Tube(Curve(2, (.074, .334, -.004), (.166, .392, -.014), left + new V3(-.012, 0, -.004)), [.038, .037, .035, .033, .032], Tint, 8), Ball(.035, _fur, 9, 6).Move(left), Hold(left, -34));
    m.Add(Leg((.036, .150, .006), (.142, .200, .006), foot), Hold(foot, -34, 1.05), Leg((-.060, .150, .010), (-.088, .110, .024), (-.092, .080, .036), .042), Claws((-.092, .080, .036), (0, -.35, 1), .046));
    // The other hand has an arrow, or the other way round.
    m.Add(Limb((-.108, .316, .004), right, Tint, _fur, .033, elbow: new V3(-.156, .262, .010)), Claws(right, (.1, -.75, .65), .058, .033, (0, 0, -1)), Arrow().Roll(180).Tip(4).Move(right + new V3(.004, .142, .024)));
    m.Add(Units.Quiver(Cream).Roll(-16).Tip(-8).Move(-.052, .186, -.118), Leaf_(.050, .090, Olive).Tip(-20).Roll(-14).Move(-.010, .340, -.150));
    return m.Add(Rock(.042, .018, .036, 12, 8, Moss, .003).Roll(26).Move(-.094, .354, -.006));
  }

  /// <summary>Whoever stands, does it by accident.</summary>
  private static Mesh Upright(double wide = 1) {
    var m = Torso(Tint, Mud, wide).Front(Cream, 22, .05, .37).Add(Units.Collar(Gold, .068, .380));
    foreach (var s in _sides) m.Add(Ball(.040, _fur, 8, 6).Scale(1, .66, 1.25).Move(s * .056, .066, .098 * wide), Claws((s * .056, .058, .098 * wide), (s * .08, .12, 1), .044, .036));
    return m;
  }

  private static Mesh Defender() {
    V3 right = (-.198, .238, .070), left = (.112, .352, .196);
    var m = Mesh.Of(Stand(), Upright(1.04), Limb((-.108, .326, 0), right, Tint, _fur, .036), Hold(right), Spear(.62, .195).Tip(-3).Roll(4).Move(right));
    // Lunch has flown against the spear. He'll find it when he wakes up.
    m.Add(Leaf_(.090, .130, Leaf).Tip(-62).Roll(58).Move(right + new V3(-.012, .372, -.004)));
    // The best defense is a good mattress.
    var bed = Mesh.Of(Box(.270, .345, .062, Tint, .020).Lift(-.172), Box(.278, .012, .070, Tint.Light, .004).Lift(-.180), Box(.278, .012, .070, Tint.Light, .004).Lift(.168));
    foreach (var x in (double[])[-.090, 0, .090]) bed.Add(Layer([(-.014, -.150), (.014, -.150), (.014, .150), (-.014, .150)], .0035, Cream, 0).Move(x, 0, .031));
    foreach (var x in (double[])[-.045, .045]) foreach (var y in (double[])[-.095, 0, .095]) bed.Add(Drop(.0120, Gold, 8, 2, .5).Move(x, y, .031));
    foreach (var y in (double[])[-.080, .084]) bed.Add(Lathe(4, Cream, 0, (.001, 0), (.001, .001)));
    m.Add(bed.Tip(-7).Turn(12).Move(.040, .222, .176));
    m.Add(Ball(.082, Cream, 12, 7).Scale(1.35, .42, .74).Tip(-10).Turn(12).Move(.038, .404, .150));
    m.Add(Tube(Curve(2, (.102, .326, 0), (.172, .372, .080), left), [.040, .039, .037, .035, .034], Tint, 8), Ball(.035, _fur, 9, 6).Move(left), Claws(left, (.10, -.80, .40), .062, .035, (0, 0, -1)));
    return m;
  }

  private static Mesh Swordsman() {
    // It has been here longer than the sword. Or the sword has been here longer than it: nobody has been awake for that.
    const double X = -.196, Z = .034;
    var m = Mesh.Of(Stand(), Rock(.076, .034, .062, 14, 3, Stone, .005, floor: 0).Move(X + .012, .040, Z));
    var sword = Mesh.Of(Plate([(-.058, .010), (.058, .010), (.054, .612), (-.054, .612)], .028, Steel, .011), Plate([(-.011, .030), (.011, .030), (.011, .604), (-.011, .604)], .033, Iron, 0));
    for (var i = 0; i < 3; i++) sword.Add(Plate([(0, .020), (.014, 0), (0, -.020), (-.014, 0)], .0355, Tint, 0).Lift(.562 - (i * .054)));
    sword.Add(Mesh.Of(Twin(Gold, .008, (.122, .676, -.013), (.122, .676, .013), (.114, .704, -.013), (.114, .704, .013), (.034, .632, -.023), (.034, .632, .023), (.030, .688, -.021), (.030, .688, .021)), Lathe(9, Walnut, .003, (.0205, .680, Walnut), (.0190, .724, Tint), (.0190, .754, Walnut), (.0210, .804)), Lathe(10, Gold, .003, (.022, .800), (.034, .822), (.030, .848), (0, .858))).Lift(-.026));
    m.Add(sword.Lift(.034).Move(X, 0, Z), Robe(1.04).Roll(8).Move(.078, .100, -.006));
    // Armor, which he has put on to feel safe while sleeping.
    foreach (var s in _sides) m.Add(Dome(.060, Gold, 10, 3, .9).Roll((s * -58) + 8).Move((s * .100) + .042, .312 + (s * -.012), -.006), Torus(.059, .0085, Tint.Light, 11, 5).Roll((s * -58) + 8).Move((s * .100) + .042, .312 + (s * -.012), -.006));
    m.Add(Twin(Tint.Shade, .012, (.082, .356, -.074), (.070, .362, -.112), (.132, .072, -.106), (.112, .072, -.166), (.118, .180, -.116), (.100, .180, -.160)).Move(.058, -.004, 0));
    // Two limbs in front of the blade and two behind it. It would take a war to get him off.
    V3 arm = (X - .026, .394, Z + .050), leg = (X - .020, .190, Z + .050), arm2 = (X - .076, .336, Z - .020), leg2 = (X - .078, .140, Z - .020);
    m.Add(Tube(Curve(2, (.136, .300, .012), (.052, .336, .124), arm + new V3(.034, -.004, .008)), [.041, .041, .039, .037, .034], Tint, 8), Ball(.035, _fur, 9, 6).Move(arm), Claws(arm, (-1, -.06, -.20), .058, .035, (0, 0, -1)));
    m.Add(Tube(Curve(2, (-.052, .320, -.010), (-.150, .330, -.052), arm2 + new V3(.030, 0, -.008)), [.040, .039, .037, .035, .033], Tint, 8), Ball(.034, _fur, 9, 6).Move(arm2), Claws(arm2, (.10, -.04, 1), .056, .034, (1, 0, 0)));
    m.Add(Leg((.100, .140, .034), (.030, .160, .130), leg, .043), Claws(leg, (-1, -.04, -.20), .056, .037, (0, 0, -1)), Leg((.030, .140, -.020), (-.110, .150, -.062), leg2, .043), Claws(leg2, (.10, -.04, 1), .056, .037, (1, 0, 0)));
    return m;
  }

  /// <summary>Not a drop.</summary>
  private static Mesh Cup(double k = 1, bool steam = true) {
    var m = Lathe(12, Snow, .002, (.018, 0, Snow.Shade), (.020, .006, Snow), (.034, .024, Tint), (.038, .034, Snow), (.039, .046), (.035, .046, Snow.Shade), (.033, .036, Olive), (0, .036));
    if (steam) m.Add(Tube(Curve(3, (0, .036, 0), (.012, .064, .004), (-.010, .092, 0), (.006, .124, -.004)), [.007, .0068, .0064, .006, .0054, .0046, .0036, .0028, .0018, .0005], Snow, 6));
    return m.Scale(k);
  }

  private static Mesh MindBender() {
    // Up is an opinion.
    var monk = Mesh.Of(Cushion(), Robe().Lift(.188), Lotus(), Units.Collar(Gold, .064, .440), Sloth().Tip(16).Move(0, .442, 0));
    var m = Mesh.Of(Stand(), Lathe(8, Birch.Shade, .003, (.026, .040), (.022, .054)), Peg(.012, .120, Birch, .002, 8).Lift(.040), monk.Lift(-.138).Roll(180).Lift(.744));
    V3 right = (-.206, .400, .120), left = (.190, .436, .128);
    m.Add(Tube(Curve(2, (-.092, .482, 0), (-.176, .460, .044), right), [.040, .042, .044, .048, .050], Tint, 9), Ball(.035, _fur, 9, 6).Move(right), Hold(right));
    m.Add(Tube(Curve(2, (.092, .482, 0), (.166, .452, .050), left + new V3(0, -.004, 0)), [.040, .042, .044, .048, .050], Tint, 9), Ball(.036, _fur, 9, 6).Scale(1.05, .72, 1.05).Move(left), Claws(left, (.1, .10, 1), .046, .036, (0, 1, 0)), Cup(1.18).Move(left + new V3(.002, .022, .006)));
    // A lantern, for everybody who comes home late from tomorrow.
    var lamp = Mesh.Of(Lathe(8, GlowWindow, .002, (.024, -.034), (.038, -.016), (.038, .014), (.024, .032)).Smooth(false), Lathe(8, Tint, .003, (.026, .030), (.050, .036), (.018, .058), (0, .070)).Smooth(false), Lathe(8, Gold, .002, (.018, -.044), (.027, -.034)).Smooth(false), Ribbon(.022, .060, Tint).Lift(-.040));
    return m.Add(Peg(.013, .720, Walnut, .003, 7).Lift(.040).Move(right.X, 0, right.Z), Tube(Curve(2, (0, .740, 0), (.010, .790, .014), (.030, .792, .046)), [.012, .011, .010, .009, .007], Walnut, 6).Move(right.X, 0, right.Z), lamp.Move(right + new V3(.030, .312, .046)));
  }

  /// <summary>Leaves around a sleeper. In autumn nobody can tell the difference.</summary>
  private static Mesh Bundle(int seed = 3) {
    var m = Ball(.150, Olive.Shade, 12, 8).Scale(1, 1.05, 1).Lift(.160);
    var dice = new Dice(seed);
    foreach (var (e, n) in ((double, int)[])[(-38, 9), (-12, 12), (14, 12), (38, 9), (62, 6), (84, 3)]) {
      for (var i = 0; i < n; i++) {
        var a = ((i + (e is -12 or 38 ? .5 : 0)) * 360.0 / n) + dice.Jitter(5);
        // Room for the face.
        if (e is > -20 and < 20 && Math.Abs(((a + 180) % 360) - 180) < (e < 0 ? 44 : 34)) continue;
        var paint = ((Paint[])[Tint, Olive, Tint.Shade, Tint, Tint.Light, Olive.Light])[(int)(dice.Next() * 6)];
        m.Add(Dry(.096, .120, paint).Tip(173 + dice.Jitter(4)).Roll(dice.Jitter(9)).Move(0, .054, .1475 + (i % 2 * .004)).Tip(-e).Turn(a).Lift(.160));
      }
    }
    // Somebody is at home, more or less.
    m.Add(Ball(.118, Sand, 14, 9).Scale(1.05, .72, .62).Move(0, .166, .098));
    foreach (var s in _sides) {
      m.Add(Ball(.0250, Mud, 9, 6).Scale(1.5, .9, .4).Roll(s * 24).Turn(s * 22).Move(s * .050, .172, .1610), Ball(.0190, Snow, 9, 6).Scale(1.1, .9, .5).Turn(s * 20).Move(s * .047, .170, .1660), Ball(.0110, Ink, 8, 5).Scale(1, 1.1, .5).Turn(s * 18).Move(s * .045, .164, .1735));
      // Eyelids at half past.
      m.Add(Hull(Mud.Light, .002, (-.025, .000, -.004), (.025, .000, -.004), (-.022, .000, .012), (.022, .000, .012), (-.018, .018, -.004), (.018, .018, -.004), (-.012, .016, .008), (.012, .016, .008)).Turn(s * 20).Move(s * .047, .170, .1660));
    }
    return m.Add(Ball(.0165, Ink, 8, 5).Scale(1.25, .85, .7).Move(0, .140, .1690));
  }

  private static Mesh Cloak() {
    var m = Mesh.Of(Stand(), Bundle().Scale(1.10).Lift(.036));
    var dice = new Dice(8);
    for (var i = 0; i < 6; i++) m.Add(Dry(.056, .072, i % 2 == 0 ? Olive : Tint.Shade).Tip(90).Turn(dice.Range(0, 360)).Move(new V3(0, .046, .168).Rotate((0, 1, 0), 24 + (i * 60) + dice.Jitter(14))));
    // One twig sticks out, so that the birds have somewhere to sit. It's taken.
    return m.Add(Tube([(.040, .330, -.030), (.080, .400, -.040), (.076, .450, -.050)], [.012, .010, .008], Walnut, 6), Tube([(.078, .394, -.040), (.124, .416, -.030)], [.008, .005], Walnut, 5), Bird(Clay, 1.05).Turn(-20).Move(.076, .448, -.050));
  }

  private static Mesh Yawn() {
    // Everybody runs, because it looks like an attack. It's a quarter past ten in the morning.
    var m = Mesh.Of(Stand(.20), Lathe(14, Walnut, .007, (.116, .046, Walnut.Shade), (.122, .072, Walnut), (.098, .170, Tint), (.101, .200, Walnut), (.106, .266), (.080, .326), (.050, .352)).Front(Tint, 14, .05, .34));
    foreach (var s in _sides) {
      m.Add(Ball(.038, _fur, 8, 6).Scale(1, .66, 1.25).Move(s * .054, .064, .094), Claws((s * .054, .058, .094), (s * .10, .12, 1), .042, .034));
      V3 hand = (s * .206, .366, .046);
      m.Add(Tube(Curve(2, (s * .088, .292, 0), (s * .170, .282, .030), hand), [.036, .035, .034, .032, .031], Walnut, 8), Cuff((s * .170, .282, .030), hand, .60, .0385, Tint, .018), Ball(.035, _fur, 9, 6).Move(hand));
      // All he needs.
      for (var i = -1; i <= 1; i++) m.Add(Tube(Curve(2, hand + new V3(i * .017, .020, .012), hand + new V3((i * .026) + (s * .008), .088, .034), hand + new V3((i * .030) + (s * .004), .146, .076)), [.0115, .0110, .0095, .0065, .0010], Cream, 6));
    }
    var head = Sloth(false, 30, 18);
    // The cap of somebody who was sent for in the middle of the night, and has decided to stay in it.
    head.Add(Nightcap(1));
    return m.Add(head.Tip(-16).Move(0, .340, .000));
  }

  private static Mesh Giant() {
    // The one they all come from. He has pulled the tree out because it was too far away to hug.
    var m = Mesh.Of(Stand(.295), Lathe(16, _fur, .012, (.196, .050, Mud), (.240, .120, _fur), (.248, .250), (.222, .390), (.170, .505), (.108, .572), (.080, .600)));
    m.Stencil(p => p.Z < .04 ? -1 : Oval(p.X, p.Y - .330, .128, .176), _ => Sand);
    // A cloth over one shoulder: forty ells, and it's still tight.
    m.Stencil(p => p.Y < .060 ? -1 : Math.Min(.300 + (p.X * .95) - p.Y + (p.Y > .3 ? (p.Y - .3) * .55 : 0), 1), _ => Tint);
    m.Stencil(p => p.Y < .060 ? -1 : .011 - Math.Abs(.300 + (p.X * .95) - p.Y + (p.Y > .3 ? (p.Y - .3) * .55 : 0)), _ => Gold);
    foreach (var s in _sides) {
      V3 sole = (s * .136, .112, .258);
      m.Add(Tube(Curve(2, (s * .110, .130, .070), (s * .178, .150, .160), sole + new V3(0, 0, -.030)), [.094, .092, .086, .078, .070], s > 0 ? Tint.Shade : _fur, 9), Lathe(11, _fur, .012, (.056, -.034), (.070, -.010), (.066, .018, Sand), (.050, .026), (0, .028)).Tip(82).Turn(s * 14).Move(sole));
      for (var i = -1; i <= 1; i++) m.Add(Tube([sole + new V3((s * .006) + (i * .034), .050, .004), sole + new V3((s * .008) + (i * .038), .092, .022), sole + new V3((s * .010) + (i * .038), .104, .056)], [.0165, .0145, .0020], Cream, 6));
    }
    // The tree doesn't mind. It's the most attention that it has had in years.
    V3 foot = (-.214, .130, .200), top = (-.268, .860, .110);
    var trunk = Tube(Curve(3, foot, (-.226, .400, .186), (-.232, .640, .150), top), [.052, .050, .049, .047, .045, .043, .041, .038, .035, .032], Walnut, 9).Smooth(false);
    for (var i = 0; i < 6; i++) { var (sin, cos) = Math.SinCos(i * Math.Tau / 6); trunk.Add(Tube([foot + new V3(sin * .018, .030, cos * .018), foot + new V3(sin * .060, -.016, cos * .060), foot + new V3(sin * (.080 + (i % 2 * .018)), -.058, cos * (.080 + (i % 2 * .018)))], [.030, .019, .002], i % 2 == 0 ? Walnut : Walnut.Light, 6).Smooth(false)); }
    m.Add(trunk);
    foreach (var (x, y, z, r, seed) in ((double, double, double, double, int)[])[(-.268, .950, .100, .122, 4), (-.352, .858, .120, .080, 6), (-.200, .872, .044, .078, 8), (-.250, .866, .186, .070, 12)]) m.Add(Rock(r, r * .82, r, 22, seed, seed % 4 == 0 ? Olive : Olive.Light, .008).Soften().Move(x, y, z));
    m.Add(Tube([(-.236, .700, .142), (-.310, .770, .130)], [.018, .010], Walnut, 6), Bird(Clay.Light, 1.5).Turn(20).Move(-.226, 1.040, .110));
    V3 high = (-.232, .482, .232), low = (-.190, .322, .254);
    m.Add(Tube(Curve(3, (-.160, .470, .000), (-.310, .470, .060), high + new V3(-.040, 0, -.010)), [.078, .078, .076, .072, .068, .064, .062], _fur, 9), Ball(.062, _fur, 10, 7).Move(high), Claws(high, (1, -.12, -.10), .096, .062, (0, 0, -1)));
    var sleeve = Curve(3, (.176, .450, .010), (.140, .360, .220), low + new V3(.050, 0, .006));
    m.Add(Tube(sleeve, [.078, .080, .080, .076, .070, .066, .063], Tint, 9), Cuff(sleeve[4], sleeve[5], .8, .0755, Gold, .024, 10), Ball(.062, _fur, 10, 7).Move(low), Claws(low, (-1, -.05, -.20), .104, .062, (0, 0, -1)));
    // Moss, ferns, and whoever lives in them.
    m.Add(Rock(.110, .040, .080, 16, 9, Moss, .006).Roll(-34).Tip(-12).Move(.150, .510, -.050), Rock(.080, .034, .060, 14, 4, Moss.Light, .005).Tip(-40).Move(-.040, .520, -.130), Rock(.060, .110, .034, 16, 7, Moss, .005).Tip(-8).Move(.080, .350, -.222));
    for (var i = 0; i < 5; i++) m.Add(Leaf_(.044, .100, i % 2 == 0 ? Olive.Light : Moss, .008).Tip(-34).Turn(170 + ((i - 2) * 34)).Move(.110 + ((i - 2) * .010), .530, -.090));
    return m.Add(Toadstool(.034, .052, Brick, Cream, 4).Tip(-30).Move(-.090, .500, -.128), Toadstool(.022, .036, Brick, Cream, 5, 4).Tip(-36).Move(-.052, .486, -.150));
  }

  // Those who are carried ----------------------------------------------------------------------------------------------------------------------------

  /// <summary>Whoever sits astride, from the seat at the origin; the neck is .226 higher. The legs go around whatever is under him.</summary>
  private static Mesh Sitting(double lean = 0, double spread = 1) {
    var m = Lathe(12, Tint, .006, (.082, 0, Mud), (.084, .026, Tint), (.092, .134), (.070, .198), (.044, .226)).Front(Cream, 22, .03, .21).Tip(lean);
    foreach (var s in _sides) m.Add(Tube([(s * .035, .022, 0), (s * .092 * spread, .004, .046), (s * .104 * spread, -.078, .036)], [.040, .038, .030], Tint.Shade, 8), Ball(.032, _fur, 8, 6).Scale(.95, .80, 1.2).Move(s * .106 * spread, -.104, .046), Claws((s * .106 * spread, -.108, .046), (s * .08, -.05, 1), .040, .031));
    return m;
  }

  /// <summary>A shell that somebody has been adding to since the beginning; its axis is X.</summary>
  private static Mesh Coil(double r, double thick) {
    const int TURNS = 26;
    var path = Enumerable.Range(0, TURNS + 1).Select(i => { var k = Math.Pow(.918, i); var a = (-150 - (i * 33)) * Math.PI / 180; return new V3(0, Math.Cos(a) * (r - thick) * k, Math.Sin(a) * (r - thick) * k); }).ToArray();
    return Tube(path, [.. path.Select((_, i) => thick * Math.Pow(.918, i) * (i == 0 ? .92 : 1))], Tint, 10).Scale(1.18, 1, 1).Banded(10, Tint, Tint, Tint.Light, Tint, Tint, Gold);
  }

  private static Mesh Rider() {
    // Hold on to your hat.
    Paint skin = Sand;
    var m = LongStand(.195, .295);
    m.Add(Slab([.. Circle(1, 16).Select(p => (p.X * (.074 - (p.Y * .010)), (p.Y * .268) - .010))], .030, skin.Shade, .010).Lift(.042));
    m.Add(Tube(Curve(3, (0, .076, -.200), (0, .090, -.060), (0, .100, .100), (0, .160, .190), (0, .214, .222)), [.018, .036, .050, .058, .060, .060, .058, .054, .050, .047, .045, .043, .040], skin, 10));
    m.Add(Coil(.150, .076).Move(0, .206, -.060));
    // His eyes are streaming back in the wind, as far as there is any.
    foreach (var s in _sides) {
      m.Add(Tube(Curve(2, (s * .022, .238, .222), (s * .044, .292, .232), (s * .060, .344, .200)), [.0130, .0115, .0100, .0090, .0085], skin, 7), Ball(.0215, skin.Light, 9, 6).Move(s * .062, .354, .194), Ball(.0125, Ink, 8, 5).Scale(1, 1.2, .5).Move(s * .0635, .357, .2125), Ball(.0040, Snow.Edge, 5, 4).Move((s * .0635) + .004, .364, .2175));
      m.Add(Tube([(s * .020, .200, .256), (s * .034, .190, .286)], [.0085, .0060], skin, 6));
    }
    m.Add(Tube([(-.022, .206, .2580), (0, .200, .2640), (.022, .206, .2580)], [.0028], Mud, 4), Lathe(9, Tint, .003, (.052, -.012), (.052, .012)).Tip(40).Move(0, .176, .204));
    // Saddle, tied around the shell twice, because of the bends.
    m.Add(Twin(Mud, .008, (.092, .306, -.130), (.092, .306, .030), (.072, .350, -.124), (.072, .350, .024), (.060, .322, -.136), (.060, .322, .036)));
    m.Add(Sitting(17).Move(0, .322, -.052));
    V3 right = (-.166, .416, .110), left = (.078, .404, .128);
    m.Add(Limb((-.082, .492, .000), right, Tint.Shade, _fur, .031), Hold(right, 0, .92), Limb((.082, .492, .000), left, Tint.Shade, _fur, .031), Spear(.62, .30).Tip(4).Roll(6).Move(right));
    foreach (var s in _sides) m.Add(Tube(Curve(2, left, (.050 + (s * .020), .330, .180), (s * .044, .196, .214)), [.0045], Mud, 4));
    // The scarf thinks that this is a hurricane.
    m.Add(Torus(.056, .018, Cream, 12, 5).Tip(14).Move(0, .524, .010));
    foreach (var (x, l, w, rise, paint) in ((double, double, double, double, Paint)[])[(-.024, .250, .054, .030, Cream), (.026, .200, .048, .052, Tint.Light)])
      m.Add(Slab([(-w * .4, 0), (w * .4, 0), (w * .5, -l * .5), (w * .6, -l), (0, -l * .86), (-w * .6, -l), (-w * .5, -l * .5)], .012, paint, .004, bevelBottom: true).Refine(.06).Map(p => p + new V3(0, (Math.Sin(p.Z * -34) * .014) + (-p.Z * rise), 0)).Move(x, 0, -.040).Turn(-58).Move(0, .520, .004).Wind(p => Math.Clamp(p.X * 4, 0, 1)));
    return m;
  }

  private static Mesh Knight() {
    // The tortoise has been after this leaf since the reign of the last dynasty. It's gaining on it.
    Paint skin = Olive.Light;
    var m = LongStand(.205, .305);
    foreach (var s in _sides) foreach (var (z, turn) in ((double, double)[])[(.112, 24), (-.150, 150)]) m.Add(Lathe(8, skin, .007, (.044, .042, skin.Shade), (.044, .062, skin), (.038, .110), (.046, .150)).Smooth(false).Move(s * .092, 0, z), Claws((s * .092, .056, z + .008), (s * Math.Sin(turn * Math.PI / 180) * .5, .16, 1), .030, .042));
    m.Add(Lathe(14, Sand, .006, (.108, .086, Sand.Shade), (.132, .098, Sand), (.128, .112)).Scale(1, 1, 1.45).Move(0, 0, -.016));
    m.Add(Lathe(14, Tint, .008, (.140, .072, Gold), (.143, .092, Tint), (.134, .148), (.112, .204), (.078, .246), (.036, .266), (0, .270)).Scale(1, 1, 1.42).Move(0, 0, -.016));
    foreach (var (n, r, y, tilt, w) in ((int, double, double, double, double)[])[(8, .116, .180, 62, .074), (5, .056, .254, 26, .062)]) {
      for (var i = 0; i < n; i++) {
        var (sin, cos) = Math.SinCos((i + .5) * Math.Tau / n);
        m.Add(Lathe(6, Gold, .003, (w * .54, -.006, Gold), (w * .50, .008, Tint.Light), (w * .22, .010, Tint.Light)).Smooth(false).Aim((sin * Math.Sin(tilt * Math.PI / 180), Math.Cos(tilt * Math.PI / 180), cos * Math.Sin(tilt * Math.PI / 180))).Move(sin * r, y, (cos * r * 1.42) - .016));
      }
    }
    m.Add(Tube([(0, .130, .120), (0, .142, .190), (0, .176, .232)], [.052, .044, .040], skin, 9).Smooth(false), Torus(.0470, .0100, Gold, 10, 5).Aim((0, .5, .9)).Move(0, .148, .196));
    m.Add(Twin(skin, .009, (.036, .166, .206), (.044, .206, .206), (.024, .238, .216), (.036, .168, .262), (.036, .206, .264), (.016, .176, .290), (.013, .200, .288)), SideEyes((.0385, .208, .242), 66, 8, .80), Tube([(-.030, .186, .268), (0, .180, .2915), (.030, .186, .268)], [.0030], Walnut, 4));
    foreach (var s in _sides) m.Add(Hull(skin.Shade, .003, (s * .024, .232, .224), (s * .046, .222, .222), (s * .024, .228, .262), (s * .042, .218, .256), (s * .028, .242, .230), (s * .042, .234, .228)));
    // The leaf, on a rod that is exactly one step longer than the tortoise.
    m.Add(Tube(Curve(3, (.044, .262, .060), (.070, .350, .150), (.078, .392, .250), (.072, .366, .306)), [.0105, .0100, .0095, .0090, .0082, .0076, .0070, .0062, .0054, .0044], Birch, 6), Tube((.072, .366, .306), (.072, .296, .312), .0026, Cream, 4), Leaf_(.072, .098, Leaf).Roll(180).Tip(10).Turn(-20).Move(.072, .306, .312));
    m.Add(Twin(Mud, .007, (.088, .246, -.112), (.088, .246, .034), (.070, .282, -.108), (.070, .282, .030)), Sitting(0, 1.42).Move(0, .276, -.040));
    foreach (var s in _sides) m.Add(Dome(.050, Gold, 10, 3).Roll(s * -58).Move(s * .078, .446, -.040));
    V3 right = (-.172, .366, .070), left = (.112, .352, .072);
    m.Add(Limb((-.088, .442, -.035), right, Tint.Shade, _fur, .032), Hold(right), Limb((.088, .442, -.035), left, Tint.Shade, _fur, .032), Claws(left, (-.2, -.3, 1), .042, .032), Lance().Tip(20).Roll(1.5).Move(right));
    return m;
  }

  /// <summary>Between two points at the same height, as deep as whoever lies in it is heavy; it hangs along X.</summary>
  private static Mesh Hammock(double half, double sag, double wide, Paint cloth) {
    const int STEPS = 10;
    var rings = new List<V3[]>();
    for (var i = 0; i <= STEPS; i++) {
      var u = -1 + (2.0 * i / STEPS);
      var (w, deep) = (wide * (.16 + (.84 * Math.Pow(Math.Cos(u * Math.PI / 2), .7))), -sag * (1 - (u * u)));
      V3 At(double k, double off) => new(u * half, deep + (Math.Abs(k) * w * .55) + off, k * w);
      rings.Add([At(-1, .010), At(-.55, 0), At(0, 0), At(.55, 0), At(1, .010), At(1, -.004), At(.55, -.014), At(0, -.016), At(-.55, -.014), At(-1, -.004)]);
    }
    var m = Loft(rings, cloth);
    return m.Repaint((c, _, p) => (int)Math.Floor((c.X / half * 5) + 20) % 2 == 0 ? Cream : p).Wind(_ => .12);
  }

  private static Mesh Catapult() {
    // The plan is to throw the stone. Nobody has told the one who sleeps next to it.
    var m = new Mesh();
    foreach (var s in _sides) {
      m.Add(Block(.036, .046, .47, Oak, .009).Move(s * .105, .118, 0));
      foreach (var z in (double[])[-.150, .150]) m.Add(Units.Wheel(.082).Roll(s * -90).Move(s * .126, .082, z));
      m.Add(Plate([(-.110, 0), (.110, 0), (.090, .070), (0, .096), (-.090, .070)], .018, Tint, .006).Turn(90).Move(s * .130, .148, .010), Leaf_(.046, .066, Cream).Roll(180).Turn(s * 90).Move(s * .142, .228, .010));
      V3[] pole = Curve(3, (s * .100, .100, .120), (s * .108, .300, .110), (s * .126, .470, -.010), (s * .150, .530, -.150));
      m.Add(Bamboo(pole, .021, .013, 2), Lathe(9, Walnut, .003, (.030, -.012), (.030, .012)).Move(s * .101, .146, .1195), Tube(pole[^1], (s * .096, .134, -.196), .0052, Cream, 5));
    }
    foreach (var z in (double[])[-.195, .195]) m.Add(Block(.25, .040, .040, Walnut, .008).Move(0, .1165, z));
    m.Add(Peg(.019, .180, Walnut, .003, 8).Lift(-.090).Roll(90).Move(0, .158, -.180));
    var bed = Hammock(.146, .128, .078, Tint);
    bed.Add(Sloth(true, 0, 14).Scale(.62).Move(-_center * .62).Tip(-12).Roll(-58).Move(.066, -.026, .020), Ball(.070, Tint.Light, 10, 7).Scale(1.3, .72, .92).Move(-.004, -.070, .000), Rock(.060, .056, .060, 22, 11, Stone, .006).Move(-.072, -.034, .004));
    // The blanket, and the arm that has mistaken the stone for a pillow.
    bed.Add(Tube([(.030, -.060, .052), (-.014, -.032, .072), (-.056, -.016, .066)], [.021, .020, .018], _fur, 7), Claws((-.056, -.016, .066), (-1, -.2, -.1), .032, .020, (0, 0, -1)));
    m.Add(bed.Move(0, .538, -.150));
    return m.Add(Flag(.36, .15, .095).Move(.105, .140, -.195));
  }

  private static Mesh Explorer() {
    // Sleepwalkers mustn't be woken up. This one has got as far as the third continent.
    var m = Mesh.Of(Torso(Sand, Tint, .96).Front(Cream, 20, .06, .37), Units.Collar(Tint, .070, .378));
    foreach (var s in _sides) {
      var ahead = s > 0 ? .070 : .010;
      m.Add(Tube([(s * .050, .070, 0), (s * .054, .036, ahead * .6)], [.036, .030], _fur, 7), Ball(.038, _fur, 8, 6).Scale(1, .62, 1.30).Move(s * .056, .026, ahead + .020), Claws((s * .056, .020, ahead + .020), (0, .14, 1), .040, .034));
    }
    V3 right = (-.120, .316, .190), left = (.108, .322, .196);
    m.Add(Limb((-.098, .330, 0), right, Sand.Shade, _fur, .034, elbow: new V3(-.118, .316, .090)), Limb((.098, .330, 0), left, Sand.Shade, _fur, .034, elbow: new V3(.114, .322, .094)), Claws(left, (0, -.30, 1), .060, .034));
    // A stick with a lantern on it, for the others: he doesn't need it.
    m.Add(Staff(.58, .285).Tip(-3).Roll(5).Move(right), Hold(right), Tube(Curve(2, right + new V3(-.024, .288, -.014), right + new V3(-.036, .330, .010), right + new V3(-.030, .322, .046)), [.012, .011, .010, .009, .007], Walnut, 6));
    m.Add(Mesh.Of(Lathe(8, GlowWindow, .002, (.018, -.026), (.028, -.012), (.028, .010), (.018, .024)).Smooth(false), Lathe(8, Tint, .002, (.020, .022), (.038, .027), (.014, .044), (0, .052)).Smooth(false), Lathe(8, Gold, .002, (.013, -.034), (.020, -.026)).Smooth(false)).Move(right + new V3(-.030, .266, .048)));
    // The bed comes along. It's larger than he is, and so is the pillow.
    m.Add(Lathe(13, Tint, .008, (.080, -.150, Cream), (.084, -.110, Tint), (.084, -.030, Cream), (.084, .030, Tint), (.084, .110, Cream), (.080, .150)).Roll(90).Move(0, .220, -.178), Ball(.090, Cream, 12, 7).Scale(1.30, .46, .82).Tip(-10).Roll(6).Move(.006, .338, -.180));
    foreach (var s in _sides) {
      m.Add(Lathe(11, Tint.Shade, 0, (.046, 0), (.046, .003), (.030, .004, Cream), (.016, .005, Tint.Shade), (0, .006)).Roll(s * -90).Move(s * .1500, .220, -.178), Torus(.0850, .0075, Mud, 13, 4).Roll(90).Move(s * .070, .220, -.178));
      m.Add(Tube([(s * .070, .300, -.150), (s * .078, .362, -.030), (s * .088, .330, .060), (s * .102, .262, .062), (s * .104, .200, .020)], [.0105], Mud, 5));
    }
    var head = Sloth(false, 0, 18).Add(Nightcap(-1));
    return m.Add(head.Tip(-12).Roll(4).Move(0, .386, .006));
  }

  // The fleet. The current knows the way ---------------------------------------------------------------------------------------------------------------

  /// <summary>Whoever is responsible for the ship, with both hands in the sleeves. The neck is .264 above the seat.</summary>
  private static Mesh Mate(double k = .66) {
    var m = Robe().Add(Tube(Curve(2, (-.098, .196, .000), (-.122, .150, .070), (0, .136, .128), (.122, .150, .070), (.098, .196, .000)), [.040, .042, .043, .044, .045, .044, .043, .042, .040], Tint.Shade, 8), Units.Collar(Gold, .062, .254));
    foreach (var s in _sides) m.Add(Tube([(s * .070, .034, .020), (s * .166, .026, .058), (s * .050, .022, .122)], [.048, .042, .036], Tint.Shade, 7), Ball(.034, _fur, 7, 5).Scale(1.2, .7, 1).Move(s * .036, .022, .130));
    return m.Scale(k);
  }

  private static Mesh Mast(double height, double r = .016) => Units.Mast(height, r);

  /// <summary>Square, with the only sign that they have ever agreed on: an eye that is closed.</summary>
  private static Mesh Sail(double w, double h, double belly, Paint cloth, Paint sign, double size = 1, double up = .55) {
    var m = Units.Sail(w, h, belly, cloth, (u, _) => cloth.Ramp != Ink.Ramp && Math.Abs(u) > .76);
    var eye = Mesh.Of(Tube(Curve(3, (-.070 * size, h * up, .001), (-.036 * size, (h * up) - (.030 * size), .002), (.036 * size, (h * up) - (.030 * size), .002), (.070 * size, h * up, .001)), [.0070 * size, .0090 * size, .0105 * size, .0115 * size, .0120 * size, .0120 * size, .0115 * size, .0105 * size, .0090 * size, .0070 * size], sign, 6));
    foreach (var (x, a) in ((double, double)[])[(-.052, -44), (-.026, -20), (0, 0), (.026, 20), (.052, 44)]) eye.Add(Hull(sign, 0, (-.0060 * size, 0, -.002), (.0060 * size, 0, -.002), (0, 0, .006 * size), (0, -.030 * size, .001)).Roll(a).Move(x * size, (h * up) - (.034 * size) + (Math.Abs(x) * .42 * size), 0));
    return m.Add(eye.OnSail(w, h, belly));
  }

  private static Mesh Raft() {
    // The crew has been at sea for eleven days, and on board for none of them.
    var m = new Mesh();
    double[] lengths = [.45, .50, .47, .51, .46, .49, .44];
    for (var i = 0; i < 7; i++) m.Add(Bamboo(((i - 3) * .064, .006, -lengths[i] / 2), ((i - 3) * .064, .006, lengths[i] / 2), .0335, 3, i % 2 == 0 ? Birch.Shade : Birch));
    foreach (var z in (double[])[-.185, .185]) m.Add(Peg(.012, .430, Walnut, .002, 7).Lift(-.215).Roll(90).Move(0, .044, z));
    foreach (var s in _sides) m.Add(Bamboo((s * .212, .020, .040), (s * .238, .400, .040), .0150, 3), Tube([(s * .233, .352, .040), (s * .206, .040, -.180)], [.0045], Cream, 4), Cuff((s * .222, .200, .040), (s * .2365, .380, .040), .9, .0215, Tint, .030));
    m.Add(Hammock(.230, .150, .092, Tint).Move(0, .372, .040));
    // A body, in the widest sense of the word.
    m.Add(Ball(.092, Tint.Light, 12, 8).Scale(1.24, .60, .86).Move(-.070, .268, .040), Ball(.034, _fur, 8, 6).Move(-.170, .312, .066), Ball(.034, _fur, 8, 6).Move(-.166, .316, .020), Claws((-.170, .312, .066), (-.55, .8, .1), .044, .034, (-1, 0, 0)), Claws((-.166, .316, .020), (-.55, .8, .1), .044, .034, (-1, 0, 0)));
    m.Add(Tube(Curve(2, (-.036, .290, .080), (-.058, .242, .134), (-.054, .150, .138)), [.028, .028, .026, .024, .023], _fur, 7), Ball(.026, _fur, 8, 6).Move(-.054, .144, .138), Claws((-.054, .144, .138), (0, -1, .1), .050, .026, (0, 0, 1)));
    m.Add(Mast(.52).Move(0, .040, -.140), Units.Yard(.34).Move(0, .540, -.128), Units.Yard(.30, .009).Move(0, .250, -.128), Sail(.31, .280, .046, Tint, Cream).Move(0, .254, -.120), Pennant(.12, .07).Move(.006, .568, -.140));
    m.Add(Cup(.92).Move(.080, .040, .150), Lathe(9, Clay, .003, (.022, 0), (.038, .018), (.036, .040), (.018, .052, Tint), (.010, .060), (0, .064)).Move(.140, .040, .120), Tube([(.170, .062, .120), (.190, .080, .120)], [.0080, .0055], Clay, 5));
    return m;
  }

  /// <summary>A leaf that has fallen the right way up.</summary>
  private static Mesh LeafHull(double length, double width) {
    const int STEPS = 12;
    var rings = new List<V3[]>();
    V3 At(double t, double k, double off) {
      var w = width * Math.Pow(Math.Max(0, 1 - Math.Pow(Math.Abs(t + .06), 2.1)), .80);
      var lift = (t > 0 ? .150 * Math.Pow(t, 3.2) : .050 * t * t) - .034;
      return new V3(k * w, lift + (Math.Pow(Math.Abs(k), 1.7) * .100 * Math.Min(1, w / width * 1.5)) + off, t * length / 2);
    }
    double[] ks = [-1, -.66, -.30, 0, .30, .66, 1];
    for (var i = 0; i <= STEPS; i++) {
      var t = -1 + (i * 1.94 / STEPS);
      rings.Add([.. ks.Select(k => At(t, k, 0)), .. ks.Reverse().Select(k => At(t, k, Math.Abs(k) > .9 ? .010 : .014))]);
    }
    var m = Loft(rings, Olive).Repaint((c, n, p) => n.Y > .15 ? Olive.Light : p);
    m.Add(Tube([.. Enumerable.Range(0, 9).Select(i => At(-.98 + (i * .230), 0, .016))], [.006, .008, .009, .010, .010, .010, .009, .007, .003], Moss.Light, 5));
    foreach (var s in _sides) for (var i = 0; i < 5; i++) { var t = -.70 + (i * .28); m.Add(Tube([At(t, 0, .016), At(t + .10, s * .48, .016), At(t + .17, s * .84, .014)], [.0052, .0045, .0020], Moss.Light, 4)); }
    return m;
  }

  private static Mesh Scout() {
    // It fell off a tree with him on it. Since then it's a navy.
    var m = LeafHull(.66, .126);
    m.Add(Tube(Curve(3, (0, -.022, -.300), (0, .050, -.352), (0, .130, -.340), (0, .150, -.296)), [.0165, .0160, .0150, .0140, .0130, .0120, .0115, .0110, .0115, .0125], Olive.Shade, 7));
    m.Add(Lathe(14, Cream, .008, (.076, .000), (.100, .014), (.100, .024), (.080, .036)).Scale(1, 1, .92).Move(0, .046, .040), Torus(.100, .0065, Gold, 14, 4).Scale(1, 1, .92).Move(0, .065, .040));
    m.Add(Mate(.68).Move(0, .082, .040));
    m.Add(Mast(.60).Move(0, -.010, -.092));
    // The sail is the next leaf. One has to think ahead.
    var sail = Plate([(.012, .000), (.110, .022), (.230, .010), (.300, .040), (.262, .150), (.170, .290), (.060, .400), (.012, .440)], .016, Tint, .006);
    sail.Add(Plate([(.016, .030), (.150, .078), (.268, .066), (.150, .092), (.016, .046)], .0215, Cream, 0), Plate([(.016, .150), (.110, .186), (.196, .200), (.108, .198), (.016, .164)], .0215, Cream, 0), Plate([(.016, .262), (.070, .292), (.126, .306), (.068, .302), (.016, .274)], .0215, Cream, 0));
    m.Add(sail.Turn(60).Move(0, .146, -.092).Wind(_ => .18), Tube((0, .150, -.092), (.147, .182, -.3466), .0105, Walnut, 6), Pennant(.15, .07).Turn(35).Move(0, .600, -.092));
    return m;
  }

  private static Mesh Rammer() {
    // Speed: that of the river. Brakes: none. Captain: asleep. So far it has won every time.
    var m = Mesh.Of(Lathe(12, Walnut, .010, (.096, -.340, Birch), (.108, -.322, Walnut), (.104, -.060), (.110, .180), (.100, .262)).Smooth(false).Whittle(.004, 7).Tip(90).Move(0, .020, 0));
    m.Add(Lathe(12, Brass, .006, (.112, .248), (.112, .286), (.088, .300), (.060, .352), (.024, .400), (0, .416)).Smooth(false).Tip(90).Move(0, .020, 0), Lathe(12, Tint, .004, (.1130, -.030), (.1140, .012)).Tip(90).Move(0, .020, -.196));
    foreach (var (a, z, l) in ((double, double, double)[])[(-58, -.270, .070), (40, -.120, .054)]) m.Add(Tube([(0, .100, z), (0, .100 + l, z - .020)], [.024, .014], Walnut, 7).Smooth(false).Move(0, -.020, 0).Roll(-a).Move(0, .020, 0));
    m.Add(Leaf_(.050, .080, Olive).Tip(-30).Move(.083, .118, -.136), Leaf_(.044, .066, Moss).Tip(-50).Turn(80).Move(.085, .115, -.134));
    // He's holding on to it with everything he has.
    m.Add(Robe(1.02).Tip(78).Turn(0).Move(0, .176, -.086));
    foreach (var s in _sides) {
      V3 hand = (s * .116, .040, .176), foot = (s * .114, .036, -.070);
      m.Add(Tube(Curve(2, (s * .076, .180, .110), (s * .148, .140, .160), hand), [.040, .039, .037, .035, .033], Tint, 8), Ball(.035, _fur, 9, 6).Move(hand), Claws(hand, (-s * .25, -1, .10), .058, .035, (-s, 0, 0)));
      m.Add(Leg((s * .080, .160, -.060), (s * .156, .130, -.040), foot, .044), Claws(foot, (-s * .25, -1, .05), .056, .037, (-s, 0, 0)));
      // The oars are still where somebody has left them.
      for (var i = 0; i < 3; i++) { var z = -.210 + (i * .096); if (i == 1) z -= .010; m.Add(Tube((s * .098, .070, z), (s * .262, -.026, z - .034), .0075, Birch, 5), Block(.056, .010, .032, Birch, .003).Roll(s * -30).Turn(s * 10).Move(s * .280, -.036, z - .038), Lathe(8, Gold, .002, (.018, 0), (.015, .012)).Roll(s * -90).Move(s * .104, .066, z)); }
    }
    m.Add(Mast(.52, .018).Move(0, .09, -.232), Units.Yard(.38).Move(0, .566, -.218), Sail(.36, .290, .066, Tint, Cream).Move(0, .274, -.210), Pennant(.17, .08).Move(.006, .620, -.232));
    return m;
  }

  /// <summary>Stones on top of each other. It takes half a day, and one mustn't sneeze.</summary>
  private static Mesh Cairn(double k, int seed) => Mesh.Of(Rock(.040, .020, .034, 14, seed, Granite, .003).Lift(.018), Rock(.030, .017, .028, 14, seed + 1, Stone, .003).Move(.003, .050, 0), Rock(.021, .014, .020, 12, seed + 2, Granite.Light, .002).Move(-.002, .077, .002), Rock(.012, .010, .012, 10, seed + 3, Stone.Light, 0).Move(.001, .098, 0)).Scale(k);

  private static Mesh Bomber() {
    // One stroke, and it rings for an hour. Whoever hears it lies down for a moment, and that's the end of the battle.
    var m = Units.Boat(.64, .176, .120, Oak, Tint, .09, .08);
    m.Add(Lathe(14, Walnut, .007, (.112, 0), (.104, .026)).Move(0, .116, .092), Torus(.074, .026, Tint, 14, 6).Tip(30).Move(0, .156, .080));
    m.Add(Lathe(16, Brass, .004, (.040, 0, Brass), (.094, .030, Brass), (.114, .078, Gold), (.106, .122, Gold), (.112, .132, Gold.Light), (.101, .134, Brass.Shade), (.094, .120, Brass.Shade), (.102, .078, Brass.Shade), (.082, .038, Brass.Shade), (0, .026)).Tip(34).Move(0, .158, .072));
    m.Add(Rock(.056, .054, .056, 20, 5, Stone, .005).Tip(34).Move(0, .226, .118));
    for (var i = 0; i < 6; i++) m.Add(Hull(Tint, 0, (-.012, .086, .1140), (.012, .086, .1140), (0, .104, .1110), (0, .068, .1130), (0, .086, .1170)).Turn((i * 60) + 30).Tip(34).Move(0, .158, .072));
    m.Add(Cairn(1.0, 3).Move(-.096, .122, -.040), Cairn(.82, 8).Move(-.050, .122, -.130), Cairn(.66, 12).Move(-.120, .124, -.118));
    m.Add(Mast(.52, .017).Move(0, .11, -.285), Units.Yard(.34).Move(0, .584, -.272), Sail(.32, .260, .038, Tint, Cream, .9).Move(0, .322, -.264), Pennant(.15, .075).Move(.006, .632, -.285));
    // The mallet stays in the hand, in case somebody needs it.
    m.Add(Mate(.70).Move(.076, .134, -.070));
    V3 hand = (-.040, .276, .010);
    m.Add(Tube(Curve(2, (.014, .284, -.086), (-.036, .300, -.046), hand), [.027, .027, .026, .025, .023], Tint, 7), Ball(.024, _fur, 8, 6).Move(hand), Hold(hand, 0, .66), Mesh.Of(Tube((0, -.060, 0), (0, .090, 0), .0095, Walnut, 6), Lathe(9, Cream, .003, (.018, .070), (.026, .084), (.026, .120), (.018, .134)), Lathe(9, Tint, 0, (.0270, .096), (.0270, .108)).Open()).Tip(26).Roll(24).Move(hand));
    return m;
  }

  /// <summary>White walls, a red band, a roof that keeps the sun off whoever sleeps under it.</summary>
  private static Mesh Cloister(double w, double h, double d, double roof, double over = 1.36, int windows = 3) {
    var m = Mesh.Of(Box(w, h, d, Snow, .006, w * .92, d * .92), Box(w * .955, h * .20, d * .955, Brick, .004).Lift((h * .80) - .0012), Eaves(w * over, d * over, roof, Tint, .020, .26).Lift(h + .004));
    for (var i = 0; i < windows; i++) {
      var t = windows == 1 ? 0 : -.30 + (.60 * i / (windows - 1));
      m.Add(Mesh.Of(Block(.022, .032, .008, Ink, 0), Block(.014, .022, .012, GlowWindow, 0)).Move(t * w, h * .46, d * .480), Mesh.Of(Block(.022, .032, .008, Ink, 0), Block(.014, .022, .012, GlowWindow, 0)).Turn(90).Move(w * .480, h * .46, t * d));
    }
    return m;
  }

  private static Mesh Finial(double k = 1) => Lathe(7, Gold, 0, (.016 * k, 0), (.008 * k, .014 * k), (.014 * k, .024 * k), (0, .056 * k)).Smooth(false);

  /// <summary>A piece of a mountain that has never come down. Flat on top, at the origin; what's under it hangs.</summary>
  private static Mesh Crag(double rx, double rz, double deep, int seed) => Lathe(10, Stone, 0, (.16, -1, Stone.Shade), (.46, -.62, Stone), (.80, -.28, Stone.Light), (1, -.10, Moss), (.99, .0, Moss.Light)).Smooth(false).Whittle(.045, seed).Map(p => new V3(p.X * rx, p.Y > -.05 ? 0 : p.Y * deep, p.Z * rz));

  private static Mesh Pine(double h, int seed) {
    var m = Tube([(0, 0, 0), (.010, h * .36, .004), (-.004, h * .66, 0), (.006, h * .90, 0)], [h * .050, h * .042, h * .032, h * .018], Walnut, 6).Smooth(false);
    foreach (var (x, y, z, r) in ((double, double, double, double)[])[(.24, .52, .06, .24), (-.22, .66, -.04, .22), (.04, .88, .02, .25)]) m.Add(Rock(r * h, r * h * .42, r * h * .86, 13, seed + (int)(y * 100), Olive, .002).Soften().Move(x * h, y * h, z * h));
    return m;
  }

  private static Mesh Juggernaut() {
    // The monastery wanted to see the sea. The mountain had time.
    var m = Mesh.Of(Lathe(20, Tint, .008, (.250, -.040, Tint), (.250, .004, Walnut)), Lathe(9, Birch.Shade, .004, (.052, .002), (.042, .026)), Peg(.026, .140, Birch, .002, 9).Lift(.004));
    m.Add(Crag(.236, .356, .190, 5).Lift(.262));
    // What falls off the edge is only the bath of the abbot.
    m.Add(Hull(Sky, .003, (-.150, .262, .200), (-.112, .262, .216), (-.152, .270, .190), (-.114, .270, .206), (-.154, .008, .206), (-.120, .008, .222), (-.156, .008, .194), (-.122, .008, .210)), Lathe(9, Snow, 0, (.036, .004), (.024, .014), (0, .016)).Scale(1, 1, .8).Move(-.138, 0, .206));
    m.Add(Slab([.. Circle(1, 14).Select(p => (p.X * .112, p.Y * .100))], .014, Granite, .004).Move(0, .260, .206));
    m.Add(Cloister(.236, .116, .196, .070, 1.34).Move(.004, .262, -.066), Cloister(.158, .082, .132, .064, 1.42).Move(.004, .438, -.066), Cloister(.088, .056, .076, .078, 1.60, 1).Move(.004, .576, -.066), Finial(1.2).Move(.004, .710, -.066));
    m.Add(Cloister(.062, .120, .062, .060, 1.6, 1).Move(-.170, .260, .070), Finial(.7).Move(-.170, .442, .070), Pine(.170, 4).Move(.176, .256, .096), Pine(.120, 9).Turn(120).Move(.126, .256, .208));
    m.Add(Cities.Door(.044, .068, Brick, Gold).Move(.004, .262, .034));
    // The abbot steers by not interfering.
    m.Add(Lathe(14, Cream, .008, (.070, .000), (.094, .012), (.094, .022), (.072, .032)).Scale(1, 1, .92).Move(0, .272, .212), Torus(.094, .007, Gold, 14, 4).Scale(1, 1, .92).Move(0, .289, .212), Mate(.62).Move(0, .304, .212));
    // Two sails, two eyes, both closed.
    foreach (var s in _sides) m.Add(Mast(.52, .017).Move(s * .134, .20, -.250), Units.Yard(.26, .011).Move(s * .134, .700, -.238), Sail(.245, .250, .046, Tint, Cream, .84).Move(s * .134, .444, -.230), Pennant(.13, .07).Move((s * .134) + .006, .736, -.250));
    // Ropes, so that it doesn't get any other ideas.
    foreach (var (x, z) in ((double, double)[])[(.170, .140), (.180, -.130), (-.180, -.130)]) m.Add(Tube((x * 1.02, .224, z * 1.32), (x, .004, z), .0042, Cream, 4), Lathe(6, Walnut, 0, (.013, .002), (.009, .026)).Move(x, 0, z));
    return m;
  }

  private static Mesh Dinghy() {
    // Served at two in the afternoon. It has been two in the afternoon for a while.
    var m = Lathe(16, Snow, .003, (.056, -.046, Snow.Shade), (.060, -.034, Snow), (.116, -.004), (.148, .040, Tint), (.152, .058, Snow), (.154, .080), (.142, .080, Snow.Shade), (.134, .054, Olive), (0, .054));
    for (var i = 0; i < 8; i++) m.Add(Hull(Tint, 0, (-.018, .012, .1255), (.018, .012, .1255), (0, .030, .1425), (0, -.002, .1165), (0, .012, .1330)).Turn(i * 45));
    m.Add(Bundle(5).Scale(.72).Lift(.030), Tube([(.024, .256, -.017), (.050, .306, -.028), (.048, .336, -.034)], [.0095, .0080, .0065], Walnut, 6), Tube([(.050, .302, -.028), (.084, .318, -.020)], [.0065, .0040], Walnut, 5), Bird(Clay, .92).Turn(-20).Move(.048, .334, -.034));
    foreach (var s in _sides) {
      V3 hand = (s * .166, .150, .070);
      m.Add(Tube(Curve(2, (s * .092, .160, .020), (s * .134, .168, .040), hand), [.022, .021, .020, .019, .018], _fur, 7), Ball(.021, _fur, 8, 6).Move(hand), Claws(hand, (s * .3, -.2, 1), .030, .021, (-s, 0, 0)));
      m.Add(Mesh.Of(Tube((0, .080, 0), (0, -.190, 0), .0080, Birch, 6), Dry(.066, .100, Tint).Roll(180).Lift(-.170)).Aim((-s * .70, .66, -.14)).Move(hand));
    }
    return m;
  }

  private static Mesh Pirate() {
    // The black lotus opens once in a hundred years, takes everything, and goes back to bed.
    var m = Lathe(14, Ink, .006, (.070, -.050, Ink.Shade), (.128, -.020, Ink), (.150, .030), (.142, .052), (0, .050, Walnut)).Scale(1, 1, 1.34);
    foreach (var (n, r, y, tip, w, h, one, other) in ((int, double, double, double, double, double, Paint, Paint)[])[(11, .138, -.006, 52, .104, .150, Ink, Ink.Light), (11, .126, .024, 30, .092, .128, Tint, Tint.Shade)]) {
      for (var i = 0; i < n; i++) {
        var a = (i + (y > 0 ? .5 : 0)) * 360 / n;
        var (sin, cos) = Math.SinCos(a * Math.PI / 180);
        m.Add(Plate(Petal(w, h, .52), .016, i % 2 == 0 ? one : other, .005).Tip(tip).Turn(a).Move(sin * r, y, cos * r * 1.30));
      }
    }
    m.Add(Mast(.58, .017).Move(0, .04, -.110), Units.Yard(.38).Move(0, .592, -.096), Sail(.36, .310, .070, Ink, Tint, 1.35, .74).Move(0, .278, -.090), Pennant(.17, .085).Move(.006, .632, -.110));
    foreach (var x in (double[])[-.13, -.055, .035, .115]) m.Add(Hull(Ink, .003, (x - .034, .284, -.066), (x + .034, .284, -.066), (x, .220, -.072), (x - .03, .289, -.080), (x + .03, .289, -.080)));
    // He wears a patch over an eye that is closed anyway. It's about the principle.
    var captain = Lathe(14, Ink, .007, (.118, 0, Ink.Shade), (.122, .026, Ink), (.106, .104, Tint), (.108, .126, Ink), (.112, .184), (.084, .244), (.050, .264));
    V3 right = (-.170, .130, .096);
    captain.Add(Limb((-.098, .206, 0), right, Ink, _fur, .035), Claws(right, (.1, -.3, 1), .044, .035), Limb((.098, .206, 0), (.128, .106, .104), Ink, _fur, .035), Claws((.128, .106, .104), (-.2, -.4, 1), .044, .035));
    captain.Add(Mesh.Of(Plate([(-.020, .030), (.020, .030), (.028, .120), (.044, .200), (.074, .262), (.028, .236), (-.004, .180), (-.020, .110)], .022, Steel, .008), Block(.096, .020, .034, Brass, .006).Lift(.030), Peg(.013, .056, Walnut, 0, 7).Lift(-.030), Ball(.018, Brass, 8, 5).Lift(-.036)).Tip(74).Roll(10).Move(right));
    var head = Sloth(false, 0, 14).Add(Lathe(13, Tint, .006, (.133, .0), (.137, .028), (.110, .086), (.050, .118), (0, .126)).Tip(-20).Move(0, .160, -.016), Hull(Tint, .006, (-.03, .20, -.13), (.03, .20, -.13), (.055, .135, -.235), (.012, .11, -.215), (0, .15, -.14), (0, .18, -.20)));
    head.Add(Pin(Plate(Circle(.030, 10), .010, Ink.Shade, .003), 22, 3, R + .010), Torus(.1395, .0045, Ink.Shade, 16, 4).Roll(14).Tip(-9).Move(_center).Move(0, .010, 0));
    return m.Add(captain.Add(head.Tip(-6).Roll(-9).Move(0, .254, 0)).Scale(.62).Move(0, .046, .108));
  }

  // At home ----------------------------------------------------------------------------------------------------------------------------------------------

  public override Mesh Hall() {
    // Tied down on all sides since the night when it was gone in the morning.
    var m = Mesh.Of(Lathe(12, Granite, .004, (.060, 0), (.052, .014)).Smooth(false), Peg(.024, .110, Birch, .002, 9).Lift(.008), Crag(.190, .190, .150, 3).Lift(.214));
    m.Add(Cloister(.176, .094, .166, .060, 1.38, 3).Move(-.016, .212, -.016), Cloister(.112, .066, .106, .052, 1.44, 2).Move(-.016, .360, -.016), Cloister(.062, .044, .060, .062, 1.62, 1).Move(-.016, .468, -.016), Finial(.9).Move(-.016, .571, -.016));
    m.Add(Cities.Door(.040, .060, Brick, Gold).Move(-.016, .212, .068), Cloister(.050, .080, .050, .050, 1.7, 1).Move(.122, .212, -.094), Finial(.6).Move(.122, .340, -.094), Pine(.130, 6).Move(-.120, .210, .102), Pine(.096, 3).Turn(140).Move(.128, .210, .066));
    foreach (var turn in (double[])[0, 90, 180, 270]) {
      var line = Mesh.Of(Lathe(6, Walnut, 0, (.012, 0), (.009, .040)).Tip(14).Move(0, 0, .204), Tube((0, .032, .210), (0, .204, .150), .0045, Cream, 4), Torus(.013, .0045, Cream, 7, 4).Move(0, .030, .2095));
      // Prayers count as laundry, and today is laundry day.
      if (turn < 180) for (var i = 0; i < 4; i++) line.Add(Block(.0030, .030, .025, i % 2 == 0 ? Tint : Cream, 0).Move(0, .058 + (i * .030), .197 - (i * .0122)).Wind(p => Math.Clamp((.2 - p.Y) * 2, 0, .3)));
      m.Add(line.Turn(turn));
    }
    // A rope ladder. It has been let down for you. Don't expect anybody at the top.
    var ladder = new Mesh();
    foreach (var s in _sides) ladder.Add(Tube([(s * .019, .208, .186), (s * .019, .110, .206), (s * .019, .004, .204)], [.0042], Cream, 4));
    for (var i = 0; i < 6; i++) ladder.Add(Block(.048, .0075, .0120, Birch, 0).Move(0, .026 + (i * .032), .2065 - (Math.Max(0, i - 2) * .0050)));
    return m.Add(ladder.Turn(45));
  }

  public override Mesh House() {
    // A house that rocks you to sleep, for people who have never had that problem.
    var m = Lathe(9, Moss, .003, (.122, 0), (.114, .008)).Smooth(false);
    foreach (var s in _sides) {
      V3 top = (s * .094, .218, -s * .094);
      m.Add(Tube([(s * .100, .004, -s * .100), (s * .098, .110, -s * .098), top], [.0115, .0100, .0085], Birch.Shade, 6), Lathe(6, Tint, 0, (.0130, -.008), (.0125, .012)).Move(top));
      foreach (var (x, z) in ((double, double)[])[(s * .054, -s * .022), (s * .024, -s * .052)]) m.Add(Tube(top + new V3(0, -.004, 0), (x, .084, z), .0036, Cream, 4));
    }
    // The bottom of a boat, because it has to swing.
    m.Add(Twin(Tint, .005, (.054, .084, .052), (.054, .084, -.052), (.030, .058, .034), (.030, .058, -.034)), Twin(Gold, .002, (.0565, .080, .0545), (.0565, .080, -.0545), (.0565, .087, .0545), (.0565, .087, -.0545)));
    m.Add(Box(.094, .074, .090, Snow, .005, .088, .084).Lift(.086), Box(.090, .014, .086, Brick, .002).Lift(.146), Eaves(.150, .144, .064, Tint, .014, .16).Lift(.162), Finial(.7).Lift(.224));
    return m.Add(Cities.Door(.026, .044, Brick, Ink).Move(-.012, .087, .043), Mesh.Of(Block(.026, .030, .008, Ink, 0), Block(.017, .021, .012, GlowWindow, 0)).Turn(90).Move(.0445, .120, 0));
  }
}
