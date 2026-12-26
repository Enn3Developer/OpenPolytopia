using ModelForge.Kit;
using static ModelForge.Kit.Paints;
using static ModelForge.Kit.Shapes;

namespace ModelForge.Models;

/// <summary>What players need to paint their own set: a tin of every color, a brush, and a stand that turns the piece around.</summary>
public static class PaintShop {
  public static IEnumerable<Model> All() {
    yield return new Model("table/paint_pot", PaintPot().Turn(45)) { Reach = .10, Wash = .7 };
    yield return new Model("table/brush", Brush()) { Reach = .12 };
    yield return new Model("table/turntable", Turntable()) { Reach = .3 }.Socket("piece", (0, DISC, 0));
    yield return new Model("fx/paint_drop", PaintDrop().Turn(45)) { Grounded = false, Wash = .4 };
  }

  /// <summary>As many values as there are points, from one of these to the next.</summary>
  private static double[] Along(int points, params double[] keys) => [.. Enumerable.Range(0, points).Select(i => {
    var at = (double)i / (points - 1) * (keys.Length - 1);
    var k = Math.Min((int)at, keys.Length - 2);
    return keys[k] + ((keys[k + 1] - keys[k]) * (at - k));
  })];

  // Tin ------------------------------------------------------------------------------------------------------------------

  private const double TIN = .200, HIGH = .200, FULL = .198;

  /// <summary>
  /// An open tin that is full to the brim, because from above it's the color that counts. Somebody has just stirred it, and it runs over the edge
  /// towards the player.
  /// </summary>
  private static Mesh PaintPot() {
    var m = Mesh.Of(
      Lathe(24, Steel, 0, (TIN - .008, 0, Iron), (TIN - .002, .006, Steel), (TIN - .002, HIGH), (TIN - .014, HIGH), (TIN - .014, FULL - .030)),
      Torus(TIN, .0100, Steel.Light, 24, 6).Lift(.013), Torus(TIN, .0135, Steel.Light, 24, 6).Lift(HIGH),
      // The paper around it. What is written on it is the color itself.
      Lathe(24, Cream, 0, (TIN, .022, Cream.Shade), (TIN + .002, .026, Cream), (TIN + .002, .180), (TIN, .184)).Smooth(),
      Lathe(24, Tint, 0, (TIN - .010, FULL - .008, Tint.Shade), (TIN - .034, FULL, Tint), (TIN * .55, FULL - .002), (TIN * .2, FULL + .003), (0, FULL + .004)));
    // The furrow of the stick that has stirred it.
    var spiral = Enumerable.Range(0, 34).Select(i => {
      var (sin, cos) = Math.SinCos((i * 20 * Math.PI / 180) + 2.2);
      var r = .014 + (i * .0040);
      return new V3(cos * r, 0, sin * r);
    }).ToArray();
    m.Add(Tube(spiral, Along(34, .003, .014, .016, .014, .003), Tint.Light, 6).Scale(1, .42, 1).Lift(FULL));
    // It runs over in one go and only then parts.
    (double R, double Y)[] over = [(-.066, -.012), (-.046, .003), (-.018, .0150), (.004, .0185), (.0175, .0105), (.0215, -.006), (.0150, -.020), (0, -.024), (-.030, -.024)];
    m.Add(Loft([.. Enumerable.Range(0, 17).Select(i => {
      var (sin, cos) = Math.SinCos((-46 + (i * 4.5)) * Math.PI / 180);
      var full = Math.Min(1, Math.Sqrt(Math.Max(.0004, 1 - Math.Pow((i - 8) / 8.0, 4))));
      return over.Select(p => new V3(sin * (TIN + (p.R * full)), HIGH - .002 + (p.Y * full), cos * (TIN + (p.R * full)))).ToArray();
    })], Tint, smooth: true).Outward());
    foreach (var (turn, length, r) in ((double, double, double)[])[(-9, .150, .0265), (-32, .078, .0215), (13, .100, .0225)]) m.Add(Drip(length, r).Turn(turn));
    // The handle has fallen back.
    foreach (var s in (int[])[-1, 1]) m.Add(Lathe(8, Iron, .003, (.020, 0), (.016, .016)).Roll(s * -90).Move(s * TIN, .158, 0));
    var wire = Curve(4, (-.214, .158, 0), (-.236, .142, -.110), (-.170, .074, -.255), (0, .030, -.322), (.170, .074, -.255), (.236, .142, -.110), (.214, .158, 0));
    return m.Add(Tube(wire, [.0065], Iron, 5), Lathe(8, Walnut, .003, (.014, -.062), (.021, -.040), (.021, .040), (.014, .062)).Roll(90).Move(0, .031, -.322));
  }

  /// <summary>Paint on its way down the wall: thinner in the middle, and thicker where it has stopped.</summary>
  private static Mesh Drip(double length, double r) => Lathe(9, Tint, 0,
    (0, -length - (r * 1.15)), (r * .70, -length - (r * .85)), (r, -length - (r * .10)), (r * .86, -length + (r * .80)), (r * .70, -length * .55), (r * .84, -length * .26), (r * 1.20, -.016), (0, -.004))
    .Scale(1, 1, .72).Move(0, HIGH, TIN + .004);

  // Brush ----------------------------------------------------------------------------------------------------------------

  /// <summary>Lies on the table along Z, with the wet tip at the origin.</summary>
  private static Mesh Brush() {
    const double DOWN = .049;
    return Mesh.Of(
      // Hair, dipped in paint up to a third.
      Lathe(12, Walnut, 0, (0, 0, Tint), (.010, .018, Tint), (.027, .062, Tint), (.041, .112, Tint), (.047, .152), (.0475, .186), (.0455, .222, Mud), (.040, .262)),
      Lathe(12, Brass, .003, (.041, .250, Brass), (.045, .262), (.045, .284), (.041, .290), (.041, .312), (.044, .318), (.044, .338), (.040, .344), (.037, .440), (.034, .446)),
      Lathe(12, Oak, .004, (.032, .440, Oak), (.040, .500), (.049, .620), (.048, .720), (.037, .960), (.025, 1.230), (.0205, 1.400, Cream), (.0215, 1.460), (.018, 1.520), (0, 1.532)))
      .Tip(90)
      // A wet tip hangs down.
      .Map(p => (p.X, p.Y + DOWN - (p.Z < .150 ? Math.Pow((.150 - p.Z) / .150, 2) * .034 : 0), p.Z));
  }

  // Turntable --------------------------------------------------------------------------------------------------------------

  /// <summary>How high the pieces stand on it.</summary>
  private const double DISC = .150;

  /// <summary>
  /// A disc on a foot. Rays of dark wood are let into it, and dark and light blocks into its edge, so that one sees it move however slowly it turns.
  /// </summary>
  private static Mesh Turntable() {
    const double EDGE = .800;
    var m = Mesh.Of(
      Lathe(32, Walnut, .010, (.500, 0), (.520, .022), (.430, .050), (.420, .068)),
      Lathe(48, Oak, .008, (EDGE - .040, .060, Oak.Shade), (EDGE, .078, Oak), (EDGE, DISC - .008), (EDGE - .014, DISC, Oak), (EDGE - .054, DISC, Birch), (0, DISC)));
    // A thin dark ring, and inside it the rays.
    m.Add(Lathe(48, Walnut, 0, (.745, DISC), (.741, DISC + .003), (.727, DISC + .003), (.723, DISC - .004)));
    for (var i = 0; i < 16; i++) m.Add(Slab([(-.062, .708), (0, i % 2 == 0 ? .430 : .540), (.062, .708)], .0035, i % 2 == 0 ? Walnut : Oak, .001).Turn(i * 22.5).Lift(DISC - .0005));
    for (var i = 0; i < 24; i++) m.Add(Block(.104, .040, .020, i % 2 == 0 ? Walnut : Cream, .004).Move(0, .108, EDGE - .006).Turn(i * 15));
    for (var i = 0; i < 8; i++) m.Add(Dome(.0125, Gold, 7, 2, .6).Move(0, DISC, EDGE - .034).Turn((i * 45) + 7.5));
    return m;
  }

  // Drop -------------------------------------------------------------------------------------------------------------------

  /// <summary>Thick, wet, and on its way down.</summary>
  private static Mesh PaintDrop() => Mesh.Of(
    Lathe(12, Tint, 0, (0, -.060, Tint.Shade), (.027, -.054), (.046, -.034, Tint), (.054, -.004), (.049, .026), (.035, .056), (.020, .088), (.009, .120), (0, .146)),
    Ball(.013, Tint.Edge, 7, 4).Scale(.75, 1.5, .45).Tip(-26).Move(0, .026, .0475).Turn(-26));
}
