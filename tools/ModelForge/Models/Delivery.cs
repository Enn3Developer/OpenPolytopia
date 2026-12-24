using ModelForge.Kit;
using static ModelForge.Kit.Paints;
using static ModelForge.Kit.Shapes;

namespace ModelForge.Models;

/// <summary>
/// The parcel that a new version of the game comes in: brown paper that has been on the road for a while, and a lot of string.
/// The tag is on its own, because it swings and somebody writes on it. Everything looks towards +Z.
/// </summary>
public static class Delivery {
  private const double WIDE = 2.30, HIGH = 1.16, DEEP = 1.62, STRING = .036;

  private static readonly Paint _paper = Oak.Light, _fold = Birch.Shade, _string = Cream;

  public static IEnumerable<Model> All() {
    yield return new Model("table/delivery", Parcel()) { Reach = .5 };
    yield return new Model("table/delivery_tag", Tag()) { Grounded = false, Wash = .5 };
    yield return new Model("tokens/parcel", Token()) { Grounded = false, Wash = .35 };
  }

  private static Mesh Parcel() {
    var m = Mesh.Of(Box(WIDE, HIGH, DEEP, _paper, .05));
    // The paper overlaps on the top, and is folded into a triangle at both ends, like somebody does who has done it before.
    m.Add(Box(WIDE - .06, .016, .46, _fold, .005).Move(0, HIGH - .004, .26));
    foreach (var side in (int[])[-1, 1]) {
      m.Add(Plate([(-.74, 0), (.74, 0), (.10, .66), (-.10, .66)], .022, _fold, .006).Lift(.05).Turn(side * 90).Move(side * (WIDE / 2 - .008), 0, 0));
      m.Add(Plate([(-.74, 0), (.74, 0), (.10, -.36), (-.10, -.36)], .022, _fold, .006).Lift(HIGH - .05).Turn(side * 90).Move(side * (WIDE / 2 - .014), 0, 0));
    }
    m.Add(Around(.34, along: true), Around(-.30, along: true), Around(-.16, along: false));
    // A double knot where they cross, two loops and two ends that nobody has cut.
    m.Add(Ball(.105, _string, 9, 6, .72).Move(-.16, HIGH + .075, .34), Ball(.070, _string.Shade, 8, 5, .8).Move(-.10, HIGH + .120, .40));
    foreach (var (turn, size) in ((double, double)[])[(24, 1), (196, .86)])
      m.Add(Tube([.. Curve(6, (0, .04, 0), (.20, .20, -.02), (.46, .25, .03), (.58, .12, .11), (.42, .035, .13), (.18, .05, .06), (0, .04, .01)).Select(p => p * size)], [STRING], _string, 6).Turn(turn).Move(-.16, HIGH + .045, .34));
    foreach (var (turn, length) in ((double, double)[])[(-62, 1), (-118, .8)])
      m.Add(Tube([.. Curve(5, (0, .06, 0), (.18, .07, .02), (.36, .02, -.03), (.52, .026, .02)).Select(p => p * length)], [STRING * .9], _string.Shade, 6).Turn(turn).Move(-.16, HIGH + .03, .34));
    // What it cost to send it.
    m.Add(Stamp(Teal, Gold).Roll(-4).Move(.90, HIGH - .33, DEEP / 2 + .004), Stamp(Crimson, Cream).Roll(6).Move(.56, HIGH - .30, DEEP / 2 + .002));
    foreach (var r in (double[])[.150, .108]) m.Add(Torus(r, .010, Ink, 18, 4).Tip(90).Move(.73, HIGH - .43, DEEP / 2 + .030));
    return m;
  }

  /// <summary>A piece of string all the way around the parcel, tight enough to press the edges.</summary>
  private static Mesh Around(double at, bool along) {
    var half = ((along ? WIDE : DEEP) / 2) + (STRING * .35);
    V3 At(double x, double y) => along ? (x, y, at) : (at, y, x);
    var path = new[] { At(-half, .02), At(-half, HIGH - .02), At(-half + .035, HIGH + (STRING * .4)), At(half - .035, HIGH + (STRING * .4)), At(half, HIGH - .02), At(half, .02) };
    return Tube(path, [STRING], _string, 6, smooth: false);
  }

  private static Mesh Stamp(Paint ground, Paint star) => Mesh.Of(Block(.310, .390, .014, Cream.Light, .004), Block(.246, .326, .020, ground, .003).Move(0, 0, .002), Plate(Star(5, .088, .040), .010, star, .003).Move(0, .012, .010));

  /// <summary>It hangs from the origin, where the string goes through.</summary>
  private static Mesh Tag() {
    var m = Mesh.Of(Plate([(-.17, .10), (.17, .10), (.62, -.14), (.62, -.66), (-.62, -.66), (-.62, -.14)], .034, Cream.Light, .010));
    m.Add(Torus(.062, .020, Brass, 14, 5).Tip(90).Move(0, 0, .018), Lathe(12, Ink, 0, (.044, 0), (.044, .004)).Tip(90).Move(0, 0, .018));
    m.Add(Tube(Curve(5, (-.020, 0, .020), (-.035, .110, .055), (.010, .260, .030), (.030, .370, -.060)), [.026], _string, 6), Tube(Curve(5, (.020, 0, .020), (.055, .120, .045), (.050, .260, .015), (.040, .370, -.070)), [.026], _string.Shade, 6));
    return m;
  }

  private static Mesh Token() {
    var m = Mesh.Of(Box(.360, .250, .290, _paper, .016).Lift(-.150), Box(.352, .012, .110, _fold, .003).Move(0, .094, .040));
    m.Add(Box(.374, .264, .036, _string, .006).Move(0, -.157, -.020), Box(.036, .264, .304, _string, .006).Move(-.050, -.157, 0));
    foreach (var s in (int[])[-1, 1]) m.Add(Tube([.. Curve(4, (0, 0, 0), (.060, .072, 0), (.128, .070, 0), (.122, .022, 0), (0, 0, 0)).Select(p => new V3(p.X * s, p.Y, 0))], [.017], _string, 6).Move(-.050, .112, -.020));
    m.Add(Ball(.034, _string.Shade, 8, 5).Move(-.050, .118, -.020));
    return m.Add(Plate([(-.040, .070), (.040, .070), (.080, .030), (.080, -.080), (-.080, -.080), (-.080, .030)], .020, Cream.Light, .005).Roll(-9).Move(.070, -.030, .158), Ball(.014, Brass, 7, 4).Move(.078, .022, .172));
  }
}
