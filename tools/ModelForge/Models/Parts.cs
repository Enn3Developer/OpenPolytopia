using ModelForge.Kit;
using static ModelForge.Kit.Paints;
using static ModelForge.Kit.Shapes;

namespace ModelForge.Models;

/// <summary>Shared vocabulary of the figurines: stands, limbs, weapons and flags.</summary>
public static class Parts {
  /// <summary>The round stand every land piece is glued to: player-colored rim, and a top that can be painted.</summary>
  public static Mesh Stand(double r = .215, Paint? top = null) => Lathe(20, Tint, .009, (r, 0, Tint), (r, .042, top ?? Base));

  /// <summary>Longer stand for mounted pieces.</summary>
  public static Mesh LongStand(double w = .20, double l = .30) =>
    Slab([.. Circle(1, 20).Select(p => (p.X * w, p.Y * l))], .042, Tint, .009, top: Base);

  public static Mesh Hand(V3 at, double r = .036) => Ball(r, Birch, 9, 6).Move(at);

  /// <summary>Arm from shoulder to hand with a slightly bent elbow and a wooden ball for a hand.</summary>
  public static Mesh Arm(V3 shoulder, V3 hand, Paint sleeve, double r = .036, V3? elbow = null) {
    var bend = elbow ?? (V3.Lerp(shoulder, hand, .5) + new V3(Math.Sign(shoulder.X) * .022, .004, -.012));
    return Mesh.Of(Tube([shoulder, bend, V3.Lerp(bend, hand, .84)], [r * 1.12, r, r * .94], sleeve, 8), Hand(hand, r));
  }

  /// <summary>Turned body: flared hem, belt, chest and shoulders. Neck ends at y = .39.</summary>
  public static Mesh Torso(Paint cloth, Paint belt, double wide = 1) => Lathe(14, cloth, .007,
    (.126 * wide, .04, cloth.Shade), (.132 * wide, .072, cloth), (.102 * wide, .196, belt), (.106 * wide, .224, cloth),
    (.117 * wide, .302), (.086 * wide, .366), (.05, .392));

  // Weapons: origin in the grip, pointing up --------------------------------------------------------------

  public static Mesh Sword(double length = .28, double width = .052, Paint? guard = null) => Mesh.Of(
    Plate([(-width / 2, .03), (width / 2, .03), (width * .5, length * .86), (0, length + .05), (-width * .5, length * .86)], .024, Steel, .009),
    Block(width * 2.1, .024, .036, guard ?? Brass, .007).Lift(.034),
    Peg(.0135, .062, Walnut, 0, 7).Lift(-.032),
    Ball(.019, guard ?? Brass, 8, 5).Lift(-.040));

  public static Mesh Dagger(Paint? blade = null) => Mesh.Of(
    Plate([(-.017, .02), (.017, .02), (.015, .10), (0, .15), (-.015, .10)], .018, blade ?? Steel, .006),
    Block(.062, .017, .026, Brass, .005).Lift(.020),
    Peg(.012, .062, Walnut, 0, 7).Lift(-.042));

  public static Mesh Spear(double length = .62, double grip = .24, Paint? head = null) => Mesh.Of(
    Peg(.0125, length, Oak, 0, 7).Lift(-grip),
    Plate([(-.012, 0), (.012, 0), (.036, .035), (0, .125), (-.036, .035)], .022, head ?? Steel, .008).Lift(length - grip - .005),
    Peg(.019, .03, Brass, .004, 8).Lift(length - grip - .028));

  public static Mesh Staff(double length = .60, double grip = .24) => Peg(.015, length, Walnut, .004, 7).Lift(-grip);

  public static Mesh Club(double length = .42) => Mesh.Of(
    Lathe(8, Oak, .008, (.020, -.05), (.024, .08), (.058, length * .72, Oak), (.052, length)),
    Lathe(8, Iron, .006, (.054, length * .56), (.058, length * .64)));

  public static Mesh Axe(double length = .34) => Mesh.Of(
    Peg(.014, length, Oak, 0, 7).Lift(-.10),
    Plate([(.0, -.035), (.075, -.075), (.105, 0), (.075, .075), (0, .035), (-.03, .02), (-.03, -.02)], .030, Steel, .010).Lift(length - .15));

  public static Mesh Bow(double height = .40, Paint? wood = null, Paint? cord = null) {
    var h = height / 2;
    return Mesh.Of(
      Tube(Curve(4, (0, -h, -.045), (0, -h * .72, .030), (0, 0, .052), (0, h * .72, .030), (0, h, -.045)),
        [.007, .010, .012, .013, .014, .015, .016, .017, .017, .017, .016, .015, .014, .013, .012, .010, .007], wood ?? Oak, 6),
      Peg(.021, .07, wood is null ? Walnut : wood.Value.Shade, .005, 7).Lift(-.035).Move(0, 0, .052),
      Tube((0, -h, -.045), (0, h, -.045), .0035, cord ?? Cream, 4));
  }

  public static Mesh Arrow(Paint? tip = null) => Mesh.Of(
    Peg(.0065, .26, Birch, 0, 5),
    Cone(.017, .045, tip ?? Steel, 6).Lift(.255),
    Plate([(-.020, 0), (.020, 0), (.020, .035), (0, .055), (-.020, .035)], .007, Cream, .002).Lift(.002),
    Plate([(-.020, 0), (.020, 0), (.020, .035), (0, .055), (-.020, .035)], .007, Tint, .002).Turn(90).Lift(.003));

  /// <summary>Round shield facing +Z.</summary>
  public static Mesh Buckler(double r = .112) => Mesh.Of(
    Lathe(16, Tint, .008, (r, 0, Brass), (r, .022, Brass), (r * .78, .027, Tint), (.03, .036)).Tip(90),
    Ball(.028, Brass, 10, 6).Move(0, 0, .036));

  /// <summary>Tall curved shield facing +Z, origin at its center.</summary>
  public static Mesh TowerShield() {
    static (double, double)[] Outline(double k) => [
      (-.115 * k, -.17 * k), (0, -.215 * k), (.115 * k, -.17 * k), (.125 * k, .12 * k), (.085 * k, .19 * k), (-.085 * k, .19 * k), (-.125 * k, .12 * k),
    ];
    return Mesh.Of(
      Plate(Outline(1), .028, Iron, .010),
      Plate(Outline(.84), .040, Tint, .008).Move(0, 0, .004),
      // Painted chevron and a brass boss.
      Plate([(-.092, .020), (0, -.066), (.092, .020), (.092, .066), (0, -.020), (-.092, .066)], .016, Cream, .005).Move(0, -.030, .024),
      Lathe(12, Brass, .005, (.036, 0), (.034, .010), (.014, .026), (0, .030)).Tip(90).Move(0, .058, .022));
  }

  /// <summary>Heater shield facing +Z.</summary>
  public static Mesh Heater() => Mesh.Of(
    Plate([(-.088, .10), (.088, .10), (.088, .0), (.052, -.075), (0, -.115), (-.052, -.075), (-.088, .0)], .028, Steel, .009),
    Plate([(-.068, .082), (.068, .082), (.068, .0), (.040, -.06), (0, -.09), (-.040, -.06), (-.068, .0)], .038, Tint, .007).Move(0, 0, .004),
    Plate(Star(4, .040, .015), .014, Cream, .004).Move(0, .006, .026));

  /// <summary>Pennant flying towards +X from a pole at the origin.</summary>
  public static Mesh Pennant(double w = .16, double h = .10, Paint? cloth = null) =>
    Plate([(0, 0), (w * .5, .010), (w, h * .5), (w * .5, h - .010), (0, h)], .014, cloth ?? Tint, .005).Wind(p => p.X / w * .9);

  /// <summary>Swallow-tailed banner hanging in the wind.</summary>
  public static Mesh Banner(double w = .15, double h = .11, Paint? cloth = null) =>
    Plate([(0, 0), (w, 0), (w * .74, h / 2), (w, h), (0, h)], .014, cloth ?? Tint, .005).Wind(p => p.X / w * .9);

  /// <summary>Flag pole with a brass knob and a banner near the top.</summary>
  public static Mesh Flag(double height = .34, double w = .15, double h = .10) => Mesh.Of(
    Peg(.010, height, Walnut, 0, 6),
    Ball(.018, Brass, 8, 5).Lift(height + .008),
    Banner(w, h).Move(.008, height - h - .015, 0));

  public static Mesh Crate(double s = .09, Paint? wood = null) {
    var w = wood ?? Oak;
    return Mesh.Of(
      Box(s, s, s, w, .006),
      Box(s * 1.10, s * .20, s * 1.10, w.Shade, .004),
      Box(s * 1.10, s * .20, s * 1.10, w.Shade, .004).Lift(s * .84));
  }

  public static Mesh Barrel(double r = .045, double h = .11, Paint? wood = null) {
    var w = wood ?? Oak;
    return Lathe(10, w, .004, (r * .82, 0, w), (r * .98, h * .22, Iron), (r * 1.03, h * .32, w), (r * 1.03, h * .68, Iron), (r * .98, h * .78, w), (r * .82, h, w.Shade));
  }

  /// <summary>Five-point star, the coin of the realm.</summary>
  public static Mesh StarToken(double r = .06, double thick = .026, Paint? paint = null) => Plate(Star(5, r, r * .50), thick, paint ?? Gold, .008);

  /// <summary>Leaf-shaped blade lying along +Y, bending outwards towards +Z.</summary>
  public static Mesh Frond(double length, double width, Paint paint, double droop = 230, double thick = .014) {
    var side = new List<(double, double)>();
    for (var i = 0; i <= 5; i++) {
      var t = i / 5.0;
      side.Add((Math.Sin(Math.PI * Math.Pow(t, .75)) * width / 2 * (1 - (.15 * t)) + .003, t * length));
    }
    var outline = side.Concat(side.AsEnumerable().Reverse().Select(p => (-p.Item1, p.Item2))).ToArray();
    return Plate(outline, thick, paint, .005).Refine(length * .24).Bend(droop);
  }

  /// <summary>Pointed crystal standing on the ground.</summary>
  public static Mesh Crystal(double r, double h, Paint paint, int sides = 6) => Lathe(sides, paint, 0, (r * .62, 0), (r, h * .30), (r * .82, h * .66), (0, h)).Smooth(false);

  public static Mesh Toadstool(double r, double h, Paint cap, Paint spots, int seed, int dots = 5) {
    var m = Mesh.Of(Lathe(9, Cream, .003, (r * .36, 0), (r * .28, h * .5), (r * .32, h * .74)),
      Lathe(12, cap, .005, (r * .40, h * .66, Cream.Shade), (r * .98, h * .68, cap), (r, h * .76), (r * .78, h * .96), (r * .42, h * 1.10), (0, h * 1.15)));
    var dice = new Dice(seed);
    for (var i = 0; i < dots; i++) {
      double a = (i * Math.Tau / dots) + dice.Jitter(.3), k = i % 2 == 0 ? .74 : .45;
      m.Add(Ball(r * .16, spots, 7, 4).Scale(1, .4, 1).Aim((Math.Sin(a) * k, .9, Math.Cos(a) * k)).Move(Math.Sin(a) * r * k, h * (1.13 - (k * .22)), Math.Cos(a) * r * k));
    }
    return m;
  }
}
