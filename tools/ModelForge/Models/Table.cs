using ModelForge.Kit;
using static ModelForge.Kit.Paints;
using static ModelForge.Kit.Shapes;
using static ModelForge.Models.Parts;

namespace ModelForge.Models;

/// <summary>The walnut tray the board sits in and the things lying around on the game table.</summary>
public static class Table {
  /// <summary>Table top, measured from the playing surface of the lowest tiles.</summary>
  private const double FLOOR = -.44;

  public static IEnumerable<Model> All() {
    yield return new Model("table/tray_edge", TrayEdge()) { Grounded = false, Reach = .3 };
    yield return new Model("table/tray_corner", TrayCorner()) { Grounded = false, Reach = .3 };
    yield return new Model("table/surface", Surface()) { Grounded = false, Wash = 0 };
    // It's thrown in the lobby: any face can be the one below.
    yield return new Model("table/die", Die()) { Grounded = false };
    yield return new Model("table/calendar", Calendar()) { Grounded = false };
    yield return new Model("table/day_cube_a", DayCube("012345")) { Grounded = false };
    yield return new Model("table/day_cube_b", DayCube("012678")) { Grounded = false };
    yield return new Model("table/coins", Coins(6));
    // The same without the last one on the tallest pile, which is on its own because it can be flipped.
    yield return new Model("table/coins_left", Coins(5));
    yield return new Model("table/coin", FlippingCoin()) { Grounded = false };
    // It rolls: no side of it is always the one below.
    yield return new Model("table/pencil", Pencil()) { Grounded = false };
    yield return new Model("table/compass", Compass());
    yield return new Model("table/cards", Cards());
    yield return new Model("table/scroll", Scroll());
    yield return new Model("table/mug", Mug());
    yield return new Model("table/meeples", Meeples());
    yield return new Model("table/notebook", Notebook());
  }

  /// <summary>One unit of moulding along X, inner side at z = 0; the game stretches it to the size of the map.</summary>
  private static Mesh TrayEdge() {
    static Mesh Bar(Paint paint, params (double Z, double Y)[] profile) {
      var m = new Mesh();
      for (var i = 0; i < profile.Length; i++) {
        var (a, b) = (profile[i], profile[(i + 1) % profile.Length]);
        m.Polys.Add(new Poly([(-.5, a.Y, a.Z), (-.5, b.Y, b.Z), (.5, b.Y, b.Z), (.5, a.Y, a.Z)], paint));
      }
      return m.Outward();
    }
    return Mesh.Of(
      Bar(Walnut, (0, FLOOR), (0, .100), (.012, .118), (.262, .118), (.286, .096), (.300, .040), (.300, FLOOR + .050), (.330, FLOOR + .020), (.330, FLOOR)).Repaint((c, n, p) => n.Y > .3 && n.Y < .99 ? p.Light : p),
      Bar(Brass, (.118, .110), (.118, .1215), (.142, .1215), (.142, .110)),
      Bar(Walnut.Light, (.300, -.120), (.306, -.126), (.306, -.150), (.300, -.156)));
  }

  /// <summary>Corner block with a brass plate, inner corner at the origin, reaching towards +X +Z.</summary>
  private static Mesh TrayCorner() {
    var m = Mesh.Of(Box(.345, .575, .345, Walnut, .022).Move(.1725, FLOOR, .1725), Box(.300, .016, .300, Brass, .006).Move(.166, .130, .166), Box(.240, .006, .240, Walnut, .002).Move(.166, .145, .166));
    m.Add(Lathe(4, Brass, .004, (.085, .150), (.070, .164)).Smooth(false).Move(.166, 0, .166), Lathe(10, Gold, .003, (.034, .160), (.020, .182)).Move(.166, 0, .166));
    foreach (var (x, z) in ((double, double)[])[(.048, .048), (.284, .048), (.048, .284), (.284, .284)]) m.Add(Ball(.012, Brass.Light, 7, 4).Move(x, .148, z));
    return m;
  }

  /// <summary>A plain square: the cloth and the light pool on it are drawn by its shader.</summary>
  private static Mesh Surface() {
    var m = new Mesh();
    m.Polys.Add(new Poly([(-40, 0, -40), (-40, 0, 40), (40, 0, 40), (40, 0, -40)], Teal.Shade));
    return m;
  }

  private static Mesh Die() {
    const double R = .17;
    var m = Shapes.Block(R * 2, R * 2, R * 2, Cream, .034).Lift(R);
    void Pips(V3 normal, V3 u, V3 v, params (double, double)[] at) {
      foreach (var (a, b) in at) m.Add(Ball(.030, Ink, 8, 4).Scale(1, .45, 1).Aim(normal).Move(new V3(0, R, 0) + (normal * (R - .004)) + (u * (a * .085)) + (v * (b * .085))));
    }
    // Opposite faces make seven, and one, two and three go round to the left, like on every honest die.
    Pips((0, 0, 1), (1, 0, 0), (0, 1, 0), (0, 0));
    Pips((0, -1, 0), (1, 0, 0), (0, 0, 1), (-1, 1), (1, -1));
    Pips((1, 0, 0), (0, 1, 0), (0, 0, 1), (-1, -1), (0, 0), (1, 1));
    Pips((-1, 0, 0), (0, 1, 0), (0, 0, 1), (-1, -1), (1, 1), (-1, 1), (1, -1));
    Pips((0, 1, 0), (1, 0, 0), (0, 0, 1), (-1, -1), (1, 1), (-1, 1), (1, -1), (0, 0));
    Pips((0, 0, -1), (1, 0, 0), (0, 1, 0), (-1, -1), (-1, 0), (-1, 1), (1, -1), (1, 0), (1, 1));
    return m;
  }

  /// <summary>
  /// Two cubes are enough for every day of a month: both have a 0, a 1 and a 2, and the 6 is also a 9. The digits are in front,
  /// on the right, behind, on the left, above and below, so that a quarter of a turn puts each of them upright in front.
  /// </summary>
  private static Mesh DayCube(string digits) {
    const double R = .25;
    var m = Shapes.Block(R * 2, R * 2, R * 2, Birch, .030);
    for (var i = 0; i < 6; i++) {
      var digit = Wordmark.Sign(digits[i], .016, Ink).Scale(.33, .33, 1).Move(0, 0, R);
      m.Add(i switch { 0 => digit, 1 => digit.Turn(90), 2 => digit.Turn(180), 3 => digit.Turn(-90), 4 => digit.Tip(-90), _ => digit.Tip(90) });
    }
    return m;
  }

  /// <summary>Where the cubes of the day stand, in front of a page with the rings it hangs from.</summary>
  private static Mesh Calendar() {
    var m = Mesh.Of(Box(1.30, .10, .66, Walnut, .020), Box(1.30, .07, .07, Walnut.Light, .014).Move(0, .10, .295),
      Box(1.22, .86, .07, Cream, .012).Tip(-8).Move(0, .10, -.255), Box(1.24, .20, .085, Crimson, .014).Move(0, .67, 0).Tip(-8).Move(0, .10, -.255));
    foreach (var x in (double[])[-.42, -.14, .14, .42]) m.Add(Torus(.052, .015, Brass, 12, 6).Tip(90).Turn(90).Move(x, .985, -.378));
    return m;
  }

  private static Mesh Coin() => Mesh.Of(Lathe(18, Gold, .008, (.190, 0), (.190, .046)), Lathe(18, Brass, .003, (.150, .044), (.150, .050)), Plate(Star(5, .098, .046), .020, Gold.Light, .005).Tip(-90).Lift(.052));

  /// <summary>With its middle at the origin: a star up, for heads, and a crown down, for tails.</summary>
  private static Mesh FlippingCoin() {
    var m = Mesh.Of(Lathe(18, Gold, .008, (.190, -.023), (.190, .023)), Lathe(18, Brass, .003, (.150, .021), (.150, .026)), Lathe(18, Brass, .003, (.150, .021), (.150, .026)).Tip(180));
    m.Add(Plate(Star(5, .098, .046), .020, Gold.Light, .005).Tip(-90).Lift(.027));
    return m.Add(Plate([(-.082, -.062), (.082, -.062), (.104, .048), (.048, .004), (0, .080), (-.048, .004), (-.104, .048)], .020, Gold.Light, .005).Tip(90).Lift(-.027));
  }

  private static Mesh Coins(int tallest) {
    var m = new Mesh();
    var dice = new Dice(4);
    foreach (var (x, z, n) in ((double, double, int)[])[(.42, .10, 3), (.16, .40, 1), (0, 0, tallest)]) for (var i = 0; i < n; i++) m.Add(Coin().Turn(dice.Range(0, 360)).Move(x + dice.Jitter(.018), i * .050, z + dice.Jitter(.018)));
    return m.Add(Coin().Tip(-62).Turn(-20).Move(-.25, .150, .32));
  }

  private static Mesh Pencil() => Mesh.Of(
    Lathe(6, Mustard, 0, (0, 0, Ink), (.018, .050, Birch), (.075, .230, Mustard), (.075, 2.30, Steel), (.078, 2.31, Steel), (.078, 2.45, Rose), (.070, 2.46), (.066, 2.60), (.030, 2.64)).Smooth(false).Tip(90).Lift(.066));

  private static Mesh Compass() =>
    CompassFace().Add(Plate([(0, -.26), (.030, 0), (0, .26), (-.030, 0)], .012, Steel, .004).Tip(90).Turn(28).Lift(.176), Lathe(10, Gold, .003, (.030, .160), (.020, .196)));

  /// <summary>All of it but the needle.</summary>
  internal static Mesh CompassFace() {
    var m = Mesh.Of(Lathe(28, Brass, .012, (.420, 0), (.450, .040), (.450, .110), (.400, .150)), Lathe(28, Cream, 0, (.385, .152), (0, .153)), Torus(.395, .018, Gold, 28, 6).Lift(.152));
    for (var i = 0; i < 4; i++) m.Add(Plate([(0, .030), (.040, .070), (0, .300), (-.040, .070)], .010, i == 0 ? Crimson : Ink, .002).Tip(90).Turn(i * 90).Lift(.158));
    for (var i = 0; i < 24; i++) m.Add(Shapes.Block(.008, .004, i % 6 == 0 ? .050 : .025, Ink, 0).Move(0, .154, .345).Turn(i * 15));
    return m.Add(Torus(.075, .020, Brass, 14, 6).Tip(90).Turn(90).Move(0, .075, -.510), Peg(.030, .050, Brass, .004, 8).Tip(-90).Move(0, .075, -.430));
  }

  private static Mesh Cards() {
    var m = new Mesh();
    var dice = new Dice(6);
    static (double, double)[] Card(double w, double h) => [(w, h - .06), (w - .06, h), (-w + .06, h), (-w, h - .06), (-w, -h + .06), (-w + .06, -h), (w - .06, -h), (w, -h + .06)];
    for (var i = 0; i < 9; i++) m.Add(Slab(Card(.36, .52), .016, Cream, .003).Turn(dice.Jitter(3)).Move(dice.Jitter(.012), i * .0165, dice.Jitter(.012)));
    m.Add(Slab(Card(.325, .485), .004, Navy, .001).Lift(.1485), Slab(Card(.270, .430), .003, Deep, .001).Lift(.1525), Plate(Star(8, .200, .080), .006, Brass, .001).Tip(-90).Lift(.157), Plate(Star(4, .110, .040), .006, Cream, .001).Tip(-90).Lift(.161));
    m.Add(Slab(Card(.36, .52), .016, Cream, .003).Turn(38).Move(.62, 0, .30), Slab(Card(.29, .20), .004, Sea, .001).Move(0, 0, -.22).Turn(38).Move(.62, .016, .30), Plate(Star(5, .10, .048), .006, Gold, .001).Tip(-90).Move(0, 0, -.22).Turn(38).Move(.62, .022, .30));
    foreach (var (z, w) in ((double, double)[])[(.09, .24), (.17, .20), (.25, .22), (.33, .13)]) m.Add(Slab([(w, .012), (-w, .012), (-w, -.012), (w, -.012)], .003, Straw, 0).Move(0, 0, z).Turn(38).Move(.62, .016, .30));
    return m;
  }

  private static Mesh Scroll() {
    // Half-open map held by its own rolls.
    var m = Slab([(.95, .52), (-.95, .52), (-.95, -.52), (.95, -.52)], .010, Straw, .002);
    foreach (var s in (int[])[-1, 1]) m.Add(Lathe(12, Cream, .006, (.095, -.54), (.095, .54)).Tip(90).Move(s * .98, .092, 0), Lathe(10, Oak, .006, (.040, -.64), (.030, -.60), (.030, .60), (.040, .64)).Tip(90).Move(s * .98, .092, 0));
    m.Add(Slab([(-.62, .30), (-.40, .42), (-.12, .34), (.02, .12), (-.10, -.12), (-.38, -.20), (-.66, -.06)], .005, Moss, .001).Lift(.009), Slab([(.25, -.05), (.48, .10), (.72, .02), (.76, -.22), (.52, -.38), (.28, -.28)], .005, Moss, .001).Lift(.009));
    foreach (var (x, z) in ((double, double)[])[(.10, .22), (.18, .17), (.26, .13), (.34, .06), (.40, -.02)]) m.Add(Slab([(.022, .010), (-.022, .010), (-.022, -.010), (.022, -.010)], .005, Brick, 0).Turn(-28).Move(x, .0105, z));
    foreach (var a in (double[])[45, -45]) m.Add(Slab([(.075, .012), (-.075, .012), (-.075, -.012), (.075, -.012)], .006, Crimson, 0).Turn(a).Move(.50, .014, -.12));
    foreach (var (x, z) in ((double, double)[])[(-.42, .12), (-.32, .16), (-.36, .06)]) m.Add(Cone(.045, .10, Granite, 5).Scale(1, .3, 1).Move(x, .013, z));
    return m;
  }

  internal static Mesh Mug() {
    var m = Mesh.Of(Lathe(18, Sea, .014, (.300, 0), (.330, .040), (.330, .560), (.310, .600), (.280, .590), (.280, .500)), Lathe(18, Walnut.Shade, 0, (.284, .515), (0, .516)), Lathe(18, Cream, .004, (.334, .180), (.334, .230)), Lathe(18, Cream, .004, (.334, .260), (.334, .280)));
    return m.Add(Tube(Curve(4, (0, .470, -.310), (0, .480, -.480), (0, .300, -.540), (0, .130, -.460), (0, .130, -.310)), [.042], Sea, 8));
  }

  internal static Mesh Meeple(Paint paint) => Plate([(-.150, 0), (-.045, 0), (0, .075), (.045, 0), (.150, 0), (.110, .150), (.185, .165), (.180, .215), (.075, .235), (.080, .320), (.040, .360), (-.040, .360), (-.080, .320), (-.075, .235), (-.180, .215), (-.185, .165), (-.110, .150)], .110, paint, .018);
  private static Mesh Meeples() => Mesh.Of(Meeple(Crimson).Turn(35), Meeple(Sea).Turn(62).Move(.42, 0, -.12), Meeple(Mustard).Tip(-90).Turn(120).Move(.22, .055, .42));

  private static Mesh Notebook() {
    var m = Mesh.Of(Box(1.10, .030, .78, Brick, .010), Box(1.02, .070, .72, Cream, .006).Lift(.028), Box(1.10, .026, .78, Brick, .010).Lift(.096), Box(.050, .126, .785, Brick.Shade, .010).Move(-.540, 0, 0));
    m.Add(Plate(Star(8, .19, .085), .010, Gold, .003).Tip(-90).Lift(.124), Box(.040, .008, .79, Gold, .002).Move(.38, .120, 0));
    return m;
  }
}
