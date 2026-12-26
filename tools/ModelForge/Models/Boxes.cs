using ModelForge.Kit;
using static ModelForge.Kit.Paints;
using static ModelForge.Kit.Shapes;

namespace ModelForge.Models;

/// <summary>
/// The box of a special edition: walnut, brass and the paint of its owner, with a lock that means it. The sides hang on hinges and fall open when the lid
/// is gone. Everything is on its own, because everything moves: a side stands on its hinge and looks towards +Z, and so does the lock, which hangs from the
/// origin. The bust of the tribe goes on the lid.
/// </summary>
public static class Boxes {
  /// <summary>How wide it is, how high its sides are, and how thick.</summary>
  private const double WIDE = .96, HIGH = .66, THICK = .044;

  public static IEnumerable<Model> All() {
    yield return new Model("table/box_floor", Floor()) { Reach = .25 };
    yield return new Model("table/box_front", Side(WIDE).Add(Plaque())) { Grounded = false, Reach = .14 }.Socket("lock", (0, HIGH - .060, THICK + .018));
    yield return new Model("table/box_side", Side(WIDE - (THICK * 2) - .004)) { Grounded = false, Reach = .14 };
    yield return new Model("table/box_lid", Lid()) { Grounded = false, Reach = .16 }.Socket("bust", (0, .098, 0));
    yield return new Model("table/box_lock", Lock()) { Grounded = false, Reach = .10, Wash = .7 }.Socket("key", (0, -.162, .040));
    yield return new Model("table/box_shackle", Shackle()) { Grounded = false, Reach = .10, Wash = .7 };
  }

  private static Mesh Corner(double x, double y, double turn) => Plate([(0, 0), (.115, 0), (.100, .022), (.040, .040), (.022, .100), (0, .115)], .012, Brass, .004).Roll(turn).Move(x, y, 0);

  /// <summary>A frame of walnut around a painted board, with felt on the inside. The hinge is at the bottom, and its outer face at z = THICK.</summary>
  private static Mesh Side(double wide) {
    var (half, frame) = (wide / 2, .070);
    var m = Mesh.Of(
      Block(wide, frame, THICK, Walnut, .008).Move(0, frame / 2, THICK / 2), Block(wide, frame, THICK, Walnut, .008).Move(0, HIGH - (frame / 2), THICK / 2),
      Block(wide - .02, HIGH - (frame * 1.6), THICK - .016, Tint, .004).Move(0, HIGH / 2, THICK / 2),
      // Felt that somebody has cut a little too small.
      Block(wide - .05, HIGH - .05, .006, Tint.Shade, .002).Move(0, HIGH / 2, -.001));
    foreach (var s in (int[])[-1, 1]) {
      m.Add(Block(frame, HIGH - (frame * 2) + .004, THICK, Walnut, .008).Move(s * (half - (frame / 2)), HIGH / 2, THICK / 2));
      foreach (var low in (bool[])[true, false]) m.Add(Corner(s * (half + .001), low ? -.001 : HIGH + .001, low ? s > 0 ? 90 : 0 : s > 0 ? 180 : 270).Move(0, 0, THICK - .001));
      m.Add(Lathe(8, Brass, .003, (.013, -.070), (.013, .070)).Roll(90).Move(s * wide * .27, .002, .004));
    }
    // A thin line of gold along the frame.
    foreach (var (w, h, x, y) in ((double, double, double, double)[])[
      (wide - (frame * 2) - .040, .008, 0, frame + .024), (wide - (frame * 2) - .040, .008, 0, HIGH - frame - .024), (.008, HIGH - (frame * 2) - .040, -half + frame + .024, HIGH / 2), (.008, HIGH - (frame * 2) - .040, half - frame - .024, HIGH / 2),
    ]) m.Add(Block(w, h, .006, Gold, .001).Move(x, y, THICK - .007));
    return m;
  }

  /// <summary>Where the lock hangs there is some brass, so that it doesn't scratch the paint.</summary>
  private static Mesh Plaque() => Mesh.Of(
    Plate([(-.090, .100), (.090, .100), (.104, .040), (.086, -.120), (0, -.190), (-.086, -.120), (-.104, .040)], .012, Brass, .004).Move(0, HIGH - .130, THICK + .001),
    Lathe(10, Brass, .003, (.014, -.034), (.014, .034)).Roll(90).Move(0, HIGH - .060, THICK + .018), Block(.026, .040, .030, Brass, .004).Move(-.040, HIGH - .060, THICK + .012), Block(.026, .040, .030, Brass, .004).Move(.040, HIGH - .060, THICK + .012));

  private static Mesh Floor() {
    var m = Mesh.Of(Box(WIDE + .05, .040, WIDE + .05, Walnut, .010), Box(WIDE - .10, .006, WIDE - .10, Tint, .002).Lift(.040));
    foreach (var (r, thick) in ((double, double)[])[(.330, .008), (.290, .005)]) m.Add(Torus(r, thick, Gold, 40, 4).Scale(1, .35, 1).Lift(.0465));
    foreach (var turn in (int[])[45, 135, 225, 315]) m.Add(Plate(Kit.Shapes.Star(4, .060, .016), .008, Gold, .002).Tip(-90).Move(0, .046, .470).Turn(turn));
    return m;
  }

  private static Mesh Lid() {
    var m = Mesh.Of(Box(WIDE + .06, .056, WIDE + .06, Walnut, .014), Box(WIDE - .08, .020, WIDE - .08, Tint, .008, WIDE - .12, WIDE - .12).Lift(.054),
      Lathe(28, Brass, .005, (.215, .070, Brass), (.200, .086, Walnut), (.170, .092, Gold), (.150, .100)));
    foreach (var turn in (int[])[0, 90, 180, 270]) {
      m.Add(Block(WIDE - .30, .008, .008, Gold, .001).Move(0, .0745, (WIDE / 2) - .115).Turn(turn));
      m.Add(Lathe(10, Brass, .004, (.034, 0), (.030, .012), (.012, .020)).Move((WIDE / 2) - .045, .054, (WIDE / 2) - .045).Turn(turn));
    }
    return m;
  }

  // Under lock and key --------------------------------------------------------------------------------------------------------------------

  /// <summary>It hangs from the origin on its shackle, which is on its own: it jumps up when the key turns.</summary>
  private static Mesh Lock() {
    var m = Mesh.Of(Plate([(-.080, -.085), (.080, -.085), (.094, -.110), (.094, -.200), (.066, -.242), (-.066, -.242), (-.094, -.200), (-.094, -.110)], .066, Gold, .012).Move(0, 0, 0));
    foreach (var s in (int[])[-1, 1]) m.Add(Lathe(10, Brass, .003, (.021, -.094), (.021, -.076)).Move(s * .048, 0, 0));
    m.Add(Lathe(16, Brass, .003, (.040, 0), (.036, .010)).Tip(90).Move(0, -.158, .030));
    m.Add(Lathe(10, Ink, 0, (.012, 0), (.012, .003)).Tip(90).Move(0, -.150, .040), Hull(Ink, 0, (-.005, -.152, .040), (.005, -.152, .040), (-.009, -.182, .040), (.009, -.182, .040), (-.005, -.152, .043), (.005, -.152, .043), (-.009, -.182, .043), (.009, -.182, .043)));
    foreach (var (x, y) in ((double, double)[])[(-.070, -.112), (.070, -.112), (-.062, -.216), (.062, -.216)]) m.Add(Lathe(7, Brass, .002, (.008, 0), (.006, .006)).Tip(90).Move(x, y, .031));
    return m;
  }

  private static Mesh Shackle() => Tube(Curve(5, (-.048, -.110, 0), (-.048, -.040, 0), (-.034, .004, 0), (0, .020, 0), (.034, .004, 0), (.048, -.040, 0), (.048, -.110, 0)), [.0145], Steel, 9);

  /// <summary>Opens one box, and no other. It hangs from the origin like a medal, with its beard down.</summary>
  public static Mesh Key() {
    var m = Mesh.Of(Torus(.078, .0155, Gold, 22, 7).Tip(90).Lift(-.104), Plate(Kit.Shapes.Star(5, .058, .026), .024, Gold.Light, .006).Lift(-.106));
    m.Add(Lathe(10, Gold, .003, (.0165, -.452), (.0165, -.205), (.027, -.200, Brass), (.027, -.184, Gold), (.020, -.178)));
    // Teeth for a lock that nobody else has.
    foreach (var (y, w, h) in ((double, double, double)[])[(-.434, .078, .026), (-.396, .056, .022), (-.360, .070, .018)]) m.Add(Block(w, h, .020, Gold, .004).Move((w / 2) + .004, y, 0));
    return m;
  }
}
