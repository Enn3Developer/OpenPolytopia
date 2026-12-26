using ModelForge.Kit;
using static ModelForge.Kit.Cutout;
using static ModelForge.Kit.Paints;
using static ModelForge.Kit.Shapes;
using Outline = (double X, double Y)[];

namespace ModelForge.Models;

/// <summary>
/// The figures in the middle of a coat of arms. They are drawn in a square from -1 to 1, like linocuts: few bold shapes with cuts between
/// them, because on the board the whole plaque is hardly taller than a letter.
/// </summary>
public static partial class Crests {
  /// <summary>Half of the size of a figure, how thick it is, and how much of its edge is broken.</summary>
  private const double SYMBOL = .345, THICK = .058, BROKEN = .015;

  /// <summary>The circle that all of them have to fit into: it's inside the rim of every body.</summary>
  private const double ROOM = .392;

  /// <summary>What there is to choose from. Some need less room than others to look as large.</summary>
  private static readonly (string Name, Func<Mesh> Build, double Size)[] _symbols = [
    ("star", () => Piece(Star(5, 1.06, .47)), 1), ("crown", Crown, .98), ("sun", Sun, 1), ("moon", Moon, .92), ("flame", Flame, .96), ("wave", Wave, 1), ("mountain", Mountain, 1), ("tree", Fir, 1),
    ("leaf", Leaf, .98), ("flower", Flower, .94), ("mushroom", Mushroom, .96), ("wheat", Wheat, 1), ("sword", SwordUp, 1.04), ("axe", BattleAxe, 1.02), ("bow", BowAndArrow, 1), ("hammer", Hammer, .98),
    ("anchor", Anchor, .98), ("ship", Ship, .98), ("wheel", CartWheel, .90), ("key", Key, 1.02), ("tower", Tower, 1), ("cup", Cup, .98), ("die", Die, .94), ("heart", Heart, .92),
    ("fish", Fish, .98), ("whale", Whale, 1.02), ("bird", Bird, 1), ("owl", Owl, .98), ("fox", Fox, .98), ("bear", Bear, .94), ("snail", Snail, 1), ("crab", Crab, 1.02),
  ];

  /// <summary>Puts a figure in the middle of the smallest circle around it, and gives that circle a size.</summary>
  private static Mesh Fitted(Mesh m, double r) {
    var points = m.Polys.SelectMany(poly => poly.V).Select(p => (p.X, p.Y)).Distinct().ToList();
    var (x, y) = (points.Average(p => p.X), points.Average(p => p.Y));
    // Goes towards whoever is farthest away, less and less.
    for (var step = .5; step > 1e-5; step *= .985) {
      var (fx, fy) = points.MaxBy(p => ((p.X - x) * (p.X - x)) + ((p.Y - y) * (p.Y - y)));
      (x, y) = (x + ((fx - x) * step * .2), y + ((fy - y) * step * .2));
    }
    var k = r / Math.Sqrt(points.Max(p => ((p.X - x) * (p.X - x)) + ((p.Y - y) * (p.Y - y))));
    return m.Map(p => new V3((p.X - x) * k, (p.Y - y) * k, p.Z));
  }

  // Drawing ------------------------------------------------------------------------------------------------------------------------------

  /// <summary>One piece of a figure, with holes in it if there are any.</summary>
  private static Mesh Piece(Outline outer, params Outline[] holes) => Cut(THICK, BROKEN, Tint, Tint.Shade, Sized(outer), [.. holes.Select(Sized)]);
  private static Outline Sized(Outline p) => [.. p.Select(q => (q.X * SYMBOL, q.Y * SYMBOL))];

  private static Outline Moved(IEnumerable<(double X, double Y)> p, double x, double y, double k = 1) => [.. p.Select(q => ((q.X * k) + x, (q.Y * k) + y))];
  private static Outline Spun(IEnumerable<(double X, double Y)> p, double degrees) {
    var (sin, cos) = Math.SinCos(degrees * Math.PI / 180);
    return [.. p.Select(q => ((q.X * cos) - (q.Y * sin), (q.X * sin) + (q.Y * cos)))];
  }
  private static Outline Flipped(IEnumerable<(double X, double Y)> p) => [.. p.Select(q => (-q.X, q.Y))];

  /// <summary>Points on a circle, or an ellipse, from one angle to another: 0 is on the right, 90 above.</summary>
  private static Outline Arc(double x, double y, double r, double from, double to, int steps = 10, double? tall = null) => [.. Enumerable.Range(0, steps + 1).Select(i => {
    var (sin, cos) = Math.SinCos((from + ((to - from) * i / steps)) * Math.PI / 180);
    return (x + (cos * r), y + (sin * (tall ?? r)));
  })];

  /// <summary>A disc, or an egg.</summary>
  private static Outline Disc(double x, double y, double r, int sides = 18, double? tall = null) => [.. Arc(x, y, r, 0, 360 - (360.0 / sides), sides - 1, tall)];

  /// <summary>Strokes that are smooth in themselves and meet in corners. The last one leads back to where the first one began.</summary>
  private static Outline Strokes(int steps, params Outline[] strokes) {
    var line = new List<(double X, double Y)>();
    foreach (var stroke in strokes) line.AddRange(stroke.Length < 3 ? stroke.SkipLast(1) : Curve(steps, [.. stroke.Select(p => new V3(p.X, p.Y, 0))]).SkipLast(1).Select(p => (p.X, p.Y)));
    return [.. line];
  }

  /// <summary>The right half, from above to below, and the same on the left.</summary>
  private static Outline Even(Outline right) => [.. right.Reverse(), .. right.Where(p => Math.Abs(p.X) > 1e-9).Select(p => (-p.X, p.Y))];

  /// <summary>A bar as wide as this from one point to another.</summary>
  private static Outline Bar(double x0, double y0, double x1, double y1, double wide, double? end = null) {
    double l = Math.Sqrt(((x1 - x0) * (x1 - x0)) + ((y1 - y0) * (y1 - y0))), nx = -(y1 - y0) / l / 2, ny = (x1 - x0) / l / 2, w = end ?? wide;
    return [(x0 - (nx * wide), y0 - (ny * wide)), (x1 - (nx * w), y1 - (ny * w)), (x1 + (nx * w), y1 + (ny * w)), (x0 + (nx * wide), y0 + (ny * wide))];
  }

  // Sky and land ----------------------------------------------------------------------------------------------------------------------------

  private static Mesh Crown() => Mesh.Of(
    Piece(Strip(-.76, -.80, .76, -.52)), Piece([(-.76, -.40), (.76, -.40), (.94, .36), (.46, .02), (0, .64), (-.46, .02), (-.94, .36)]),
    Piece(Disc(-.94, .46, .15, 12)), Piece(Disc(.94, .46, .15, 12)), Piece(Disc(0, .78, .17, 12)));

  private static Mesh Sun() {
    var m = Piece(Disc(0, 0, .50, 20));
    for (var i = 0; i < 8; i++) m.Add(Piece(Spun([(-.23, .62), (.23, .62), (0, 1.12)], i * 45)));
    return m;
  }

  private static Mesh Moon() {
    // A disc with a smaller one taken away. Where the two circles meet are the tips.
    const double R = .96, SMALL = .77, X = .44, Y = .10;
    double d = Math.Sqrt((X * X) + (Y * Y)), along = ((d * d) + (R * R) - (SMALL * SMALL)) / (2 * d), half = Math.Acos(along / R) * 180 / Math.PI, turn = Math.Atan2(Y, X) * 180 / Math.PI;
    double inner = 180 - (Math.Acos(((d * d) + (SMALL * SMALL) - (R * R)) / (2 * d * SMALL)) * 180 / Math.PI);
    return Piece([.. Arc(0, 0, R, turn + half, turn + 360 - half, 24), .. Arc(X, Y, SMALL, turn + 360 - inner, turn + inner, 20).Skip(1).SkipLast(1)]);
  }

  private static Mesh Flame() => Piece(
    Strokes(4, [(0, -.98), (.44, -.86), (.74, -.46), (.74, -.02), (.60, .46)], [(.60, .46), (.48, .22), (.32, .10)], [(.32, .10), (.32, .52), (.08, 1.04)], [(.08, 1.04), (-.10, .66), (-.46, .32), (-.74, -.08), (-.74, -.48), (-.44, -.86), (0, -.98)]),
    Strokes(4, [(0, -.78), (.26, -.66), (.32, -.36), (.04, .14)], [(.04, .14), (-.10, -.14), (-.32, -.38), (-.26, -.66), (0, -.78)]));

  private static Mesh Wave() => Mesh.Of(
    Piece(Strokes(5, [(-1.06, -.50), (-.78, -.30), (-.56, .06), (-.26, .54), (.18, .88), (.66, .84), (.98, .50), (1.0, .06)], [(1.0, .06), (.84, .34), (.56, .44), (.28, .30), (.16, .02), (.26, -.26), (.54, -.38), (1.06, -.40)], [(1.06, -.40), (1.06, -.56)], [(1.06, -.56), (-1.06, -.56)])),
    Piece(Strokes(5, [(-.90, -.72), (-.52, -.66), (-.14, -.76), (.22, -.80), (.56, -.70), (.90, -.70)], [(.90, -.70), (.84, -.92)], [(.84, -.92), (.56, -.92), (.22, -1.02), (-.14, -.98), (-.52, -.88), (-.84, -.92)], [(-.84, -.92), (-.90, -.72)])));

  private static Mesh Mountain() => Mesh.Of(
    Piece([(-1.06, -.78), (1.06, -.78), (.60, .10), (.38, -.18), (.24, .08), (.06, -.16), (-.12, .10), (-.34, -.12), (-.54, .08)]),
    Piece([(-.44, .25), (-.33, .08), (-.12, .30), (.06, .05), (.16, .20), (-.14, .92)]));

  private static Mesh Fir() => Mesh.Of(
    Piece(Even([(0, 1.04), (.40, .42), (.22, .42), (.60, -.08), (.36, -.08), (.82, -.66), (0, -.66)])), Piece(Strip(-.18, -1.04, .18, -.76)));

  private static Mesh Leaf() {
    // Two halves with the rib left out between them, and the stalk.
    var half = Strokes(5, [(.045, -.62), (.40, -.52), (.62, -.12), (.52, .36), (.045, 1.02)], [(.045, 1.02), (.045, -.62)]);
    var m = new Mesh();
    foreach (var side in (Outline[])[half, Flipped(half)]) m.Add(Piece(Spun(side, -38)));
    return m.Add(Piece(Spun(Bar(0, -.68, .06, -1.10, .15, .12), -38)));
  }

  private static Mesh Flower() => Mesh.Of(
    Piece([.. Enumerable.Range(0, 60).Select(i => { var a = ((i * 6) + 90) * Math.PI / 180; var r = .54 + (.50 * Math.Pow(Math.Abs(Math.Cos(2.5 * i * 6 * Math.PI / 180)), .60)); return (Math.Cos(a) * r, Math.Sin(a) * r); })], Disc(0, 0, .37, 18)),
    Piece(Disc(0, 0, .24, 14)));

  private static Mesh Mushroom() => Mesh.Of(
    Piece(Strokes(4, [(-.98, -.02), (-.86, .46), (-.46, .84), (0, .94), (.46, .84), (.86, .46), (.98, -.02)], [(.98, -.02), (.50, -.14), (0, -.17), (-.50, -.14), (-.98, -.02)]), Disc(-.46, .38, .16, 12), Disc(.08, .60, .15, 12), Disc(.46, .22, .15, 12)),
    Piece(Strokes(4, [(-.26, -.30), (0, -.32), (.26, -.30)], [(.26, -.30), (.28, -.62), (.40, -.94)], [(.40, -.94), (0, -1.0), (-.40, -.94)], [(-.40, -.94), (-.28, -.62), (-.26, -.30)])));

  private static Mesh Wheat() {
    var grain = Strokes(5, [(0, -.30), (.20, -.02), (0, .34)], [(0, .34), (-.20, -.02), (0, -.30)]);
    var m = Mesh.Of(Piece(Moved(grain, 0, .74)), Piece(Bar(0, -1.08, 0, .30, .11)));
    foreach (var s in (int[])[-1, 1]) for (var i = 0; i < 3; i++) m.Add(Piece(Moved(Spun(grain, s * -42), s * .34, .36 - (i * .43), 1.10)));
    return m;
  }

  // Things people make ------------------------------------------------------------------------------------------------------------------------

  private static Mesh SwordUp() {
    var m = new Mesh();
    foreach (var part in (Outline[])[
      [(-.15, -.26), (.15, -.26), (.15, .94), (0, 1.18), (-.15, .94)], [(-.50, -.48), (.50, -.48), (.56, -.33), (-.56, -.33)], Strip(-.085, -.92, .085, -.53), Disc(0, -1.02, .16, 12),
    ]) m.Add(Piece(Spun(part, -45)));
    return m;
  }

  private static Mesh BattleAxe() {
    var m = new Mesh();
    foreach (var part in (Outline[])[
      Strip(-.12, -1.08, .12, .98), Strokes(5, [(.21, .22), (.50, .12), (.80, -.12)], [(.80, -.12), (1.02, .46), (.80, 1.04)], [(.80, 1.04), (.50, .80), (.21, .70)], [(.21, .70), (.21, .22)]), [(-.21, .30), (-.21, .62), (-.54, .72), (-.54, .20)],
    ]) m.Add(Piece(Moved(Spun(part, -18), -.10, 0)));
    return m;
  }

  private static Mesh BowAndArrow() => Mesh.Of(
    Piece(Strokes(5, [(-.34, -1.04), (.28, -.76), (.62, 0), (.28, .76), (-.34, 1.04)], [(-.34, 1.04), (-.34, .78)], [(-.34, .78), (.08, .56), (.32, 0), (.08, -.56), (-.34, -.78)], [(-.34, -.78), (-.34, -1.04)])),
    Piece(Strip(-.42, .17, -.29, .90)), Piece(Strip(-.42, -.90, -.29, -.17)), Piece(Strip(-.84, -.085, .76, .085)), Piece([(.70, -.26), (1.12, 0), (.70, .26)]), Piece([(-1.06, .26), (-.90, 0), (-1.06, -.26), (-.72, -.26), (-.52, 0), (-.72, .26)]));

  private static Mesh Hammer() {
    // On one side it's flat, and on the other one can pull out nails with it.
    var m = new Mesh();
    foreach (var part in (Outline[])[
      [(-.74, .20), (-.74, .92), (-.44, .92), (-.44, .80), (-.02, .80), (-.02, .32), (-.44, .32), (-.44, .20)],
      Strokes(5, [(.08, .32), (.08, .80)], [(.08, .80), (.44, .88), (.78, .74), (1.0, .40)], [(1.0, .40), (.72, .50), (.48, .42), (.36, .32)], [(.36, .32), (.08, .32)]), Strip(-.10, -1.10, .16, .21),
    ]) m.Add(Piece(Spun(part, -32)));
    return m;
  }

  private static Mesh Anchor() => Mesh.Of(
    Piece(Disc(0, .82, .25, 16), Disc(0, .82, .11, 10)), Piece(Strip(-.52, .30, .52, .48)), Piece(Strip(-.10, -.80, .10, .62)),
    Piece(Strokes(6, [(-.98, -.20), (-.78, -.20), (-.58, -.20)], [(-.58, -.20), (-.46, -.56), (0, -.76), (.46, -.56), (.58, -.20)], [(.58, -.20), (.98, -.20)], [(.98, -.20), (.78, -.72), (0, -1.04), (-.78, -.72), (-.98, -.20)])),
    Piece([(-1.06, -.30), (-.46, -.30), (-.80, .10)]), Piece([(1.06, -.30), (.80, .10), (.46, -.30)]));

  private static Mesh Ship() => Mesh.Of(
    Piece(Strokes(4, [(-1.0, -.42), (1.0, -.42)], [(1.0, -.42), (.84, -.76), (.56, -.94)], [(.56, -.94), (-.56, -.94)], [(-.56, -.94), (-.84, -.76), (-1.0, -.42)])),
    Piece(Strokes(4, [(.07, 1.02), (.60, .42), (.86, -.28)], [(.86, -.28), (.07, -.28)], [(.07, -.28), (.07, 1.02)])), Piece(Strokes(4, [(-.07, .78), (-.07, -.28)], [(-.07, -.28), (-.74, -.28)], [(-.74, -.28), (-.50, .30), (-.07, .78)])));

  private static Mesh CartWheel() {
    var m = Mesh.Of(Piece(Disc(0, 0, 1.0, 28), Disc(0, 0, .72, 24)), Piece(Disc(0, 0, .26, 14)));
    for (var i = 0; i < 8; i++) m.Add(Piece(Spun(Strip(-.09, .12, .09, .80), i * 45)));
    return m;
  }

  private static Mesh Key() {
    var m = new Mesh();
    foreach (var part in (Outline[])[Strip(-.115, -1.12, .115, .22), Strip(0, -1.12, .46, -.90), Strip(0, -.74, .38, -.54)]) m.Add(Piece(Spun(part, -38)));
    return m.Add(Piece(Spun(Disc(0, .62, .48, 20), -38), Spun(Disc(0, .62, .23, 14), -38)));
  }

  private static Mesh Tower() => Mesh.Of(
    Piece([(-.62, .38), (.62, .38), (.72, .54), (.72, .98), (.42, .98), (.42, .74), (.16, .74), (.16, .98), (-.16, .98), (-.16, .74), (-.42, .74), (-.42, .98), (-.72, .98), (-.72, .54)]),
    Piece([(-.62, -.62), (.62, -.62), (.50, .24), (-.50, .24)], [.. Arc(0, -.22, .15, 0, 180, 8), (-.15, -.52), (.15, -.52)]), Piece(Strip(-.80, -1.0, .80, -.76)));

  private static Mesh Cup() {
    var m = Mesh.Of(Piece(Strokes(4, [(-.58, .92), (-.54, .34), (-.30, .02), (-.10, -.12)], [(-.10, -.12), (-.10, -.56)], [(-.10, -.56), (-.36, -.70), (-.48, -.94)], [(-.48, -.94), (.48, -.94)], [(.48, -.94), (.36, -.70), (.10, -.56)], [(.10, -.56), (.10, -.12)], [(.10, -.12), (.30, .02), (.54, .34), (.58, .92)], [(.58, .92), (-.58, .92)])));
    foreach (var s in (int[])[-1, 1]) m.Add(Piece([.. Arc(s * .56, .50, .40, s > 0 ? -80 : 260, s > 0 ? 80 : 100, 10, .34), .. Arc(s * .56, .50, .23, s > 0 ? 80 : 100, s > 0 ? -80 : 260, 8, .18)]));
    return m;
  }

  private static Mesh Die() {
    Outline Square(double s, double c) => [.. Arc(s - c, s - c, c, 0, 90, 4), .. Arc(c - s, s - c, c, 90, 180, 4), .. Arc(c - s, c - s, c, 180, 270, 4), .. Arc(s - c, c - s, c, 270, 360, 4)];
    return Piece(Spun(Square(.84, .20), 14), [.. (((double X, double Y)[])[(-.42, .42), (.42, .42), (0, 0), (-.42, -.42), (.42, -.42)]).Select(p => Spun(Disc(p.X, p.Y, .165, 12), 14))]);
  }

  private static Mesh Heart() => Piece(Even(Strokes(5, [(0, .50), (.24, .84), (.60, .88), (.94, .56), (.92, .12), (.56, -.40), (0, -.94)], [(0, -.94), (0, -.94)])));

  // Animals -----------------------------------------------------------------------------------------------------------------------------------------

  private static Mesh Fish() => Mesh.Of(
    Piece(Strokes(4, [(1.02, 0), (.78, .34), (.30, .56), (-.20, .40), (-.58, .07)], [(-.58, .07), (-.58, -.07)], [(-.58, -.07), (-.20, -.40), (.30, -.56), (.78, -.34), (1.02, 0)]), Disc(.60, .13, .11, 10), Strokes(4, [(.28, -.34), (.12, 0), (.28, .34)], [(.28, .34), (.22, 0), (.28, -.34)])),
    Piece([(-.50, 0), (-1.06, .56), (-.88, 0), (-1.06, -.56)]), Piece(Strokes(4, [(.44, .50), (.16, .84), (-.30, .82)], [(-.30, .82), (-.16, .56), (-.18, .36)], [(-.18, .36), (.10, .42), (.44, .50)])));

  private static Mesh Whale() => Mesh.Of(
    Piece(Strokes(4, [(-1.02, -.14), (-.94, .24), (-.56, .42), (-.04, .32), (.36, .02), (.58, -.04), (.70, .16)], [(.70, .16), (.66, .44), (.46, .66)], [(.46, .66), (.78, .66), (.90, .48)], [(.90, .48), (1.02, .68), (1.22, .66)], [(1.22, .66), (1.12, .40), (.98, .22), (.96, -.16), (.70, -.58), (.10, -.80), (-.50, -.78), (-.90, -.54), (-1.02, -.14)]), Disc(-.58, .02, .10, 10)),
    // What it breathes out goes up together and falls down on both sides.
    Piece([.. ((int[])[1, -1]).SelectMany(side => Strokes(5, [(.055, 0), (.07, .20), (.20, .33), (.36, .28), (.42, .10)], [(.42, .10), (.56, .34), (.38, .52), (.16, .50), (0, .36)], [(0, .36), (0, .36)]) is var half && side > 0 ? half : Flipped(half).Reverse().Skip(1)).Select(p => (p.X - .46, p.Y + .50))]));

  private static Mesh Bird() => Mesh.Of(
    Piece(Strokes(4, [(1.06, .46), (.80, .60), (.60, .80), (.34, .76), (.18, .50), (-.12, .30), (-.52, .16), (-1.04, .12)], [(-1.04, .12), (-.80, -.18), (-.40, -.46), (.10, -.56), (.52, -.36), (.74, .06), (.78, .38), (1.06, .46)]), Disc(.52, .54, .085, 10), Strokes(4, [(-.48, 0), (.02, -.08), (.40, .14)], [(.40, .14), (.32, -.16), (.02, -.24), (-.48, 0)])),
    Piece(Bar(.02, -.58, -.08, -.98, .13)), Piece(Bar(.30, -.54, .26, -.98, .13)));

  private static Mesh Owl() => Mesh.Of(
    Piece(Strokes(4, [(-.72, .98), (-.40, .80), (0, .74), (.40, .80), (.72, .98)], [(.72, .98), (.76, .40), (.76, -.20), (.50, -.80), (0, -1.0), (-.50, -.80), (-.76, -.20), (-.76, .40), (-.72, .98)]), Disc(-.34, .38, .27, 16), Disc(.34, .38, .27, 16), [(0, .22), (-.12, .02), (0, -.16), (.12, .02)]),
    Piece(Disc(-.32, .38, .13, 10)), Piece(Disc(.32, .38, .13, 10)));

  private static Mesh Fox() => Mesh.Of(
    Piece([(-.94, .98), (-.42, .56), (.42, .56), (.94, .98), (.86, .10), (.50, -.30), (0, -.98), (-.50, -.30), (-.86, .10)], [(-.60, .10), (-.22, -.08), (-.30, .16)], [(.60, .10), (.30, .16), (.22, -.08)]));

  private static Mesh Bear() => Mesh.Of(
    Piece([.. Arc(0, -.10, .84, -90, 270, 30, .80).SkipLast(1)], Disc(-.34, .14, .10, 10), Disc(.34, .14, .10, 10), Disc(0, -.34, .36, 18, .29)), Piece(Disc(-.66, .66, .30, 14)), Piece(Disc(.66, .66, .30, 14)), Piece(Disc(0, -.24, .17, 12, .12)));

  private static Mesh Snail() {
    // The shell is a spiral with a groove between its turns.
    Outline Spiral() {
      const int STEPS = 44;
      (double, double) At(double t, double side) {
        var (a, w) = ((-62 + (t * 720)) * Math.PI / 180, .112 * (1 - (.30 * t)));
        var r = .66 - (t * .56) + (side * w);
        return ((Math.Cos(a) * r) - .20, (Math.Sin(a) * r) + .20);
      }
      return [.. Enumerable.Range(0, STEPS + 1).Select(i => At((double)i / STEPS, 1)), .. Enumerable.Range(0, STEPS + 1).Select(i => At(1 - ((double)i / STEPS), -1))];
    }
    return Mesh.Of(Piece(Spiral()),
      Piece(Strokes(4, [(-1.04, -.92), (.50, -.92)], [(.50, -.92), (.90, -.70), (1.02, -.20), (.92, .16), (.70, .10), (.62, -.26), (.48, -.60)], [(.48, -.60), (.10, -.72), (-.40, -.72), (-1.04, -.92)])), Piece(Bar(.76, .08, .62, .58, .11)), Piece(Bar(.90, .08, 1.02, .54, .11)), Piece(Disc(.61, .62, .11, 9)), Piece(Disc(1.03, .58, .11, 9)));
  }

  private static Mesh Crab() {
    var m = Piece(Strokes(4, [(-.66, -.14), (-.48, .20), (0, .30), (.48, .20), (.66, -.14)], [(.66, -.14), (.44, -.56), (0, -.68), (-.44, -.56), (-.66, -.14)]), Disc(-.20, .02, .10, 10), Disc(.20, .02, .10, 10));
    foreach (var s in (int[])[-1, 1]) {
      Outline S(Outline p) => s > 0 ? p : Flipped(p);
      m.Add(Piece(S(Bar(.48, .10, .80, .36, .17))), Piece(S(Strokes(4, [(.62, .34), (.52, .72), (.76, 1.06)], [(.76, 1.06), (.84, .68)], [(.84, .68), (1.06, .98)], [(1.06, .98), (1.16, .58), (.94, .28), (.62, .34)]))));
      foreach (var (x0, y0, x1, y1, x2, y2) in ((double, double, double, double, double, double)[])[(.58, -.16, .92, -.06, 1.08, -.34), (.52, -.36, .86, -.40, .96, -.72), (.36, -.54, .62, -.68, .64, -1.02)]) m.Add(Piece(S([.. Bar(x0, y0, x1, y1, .15)])), Piece(S(Bar(x1 - ((x2 - x1) * .1), y1 - ((y2 - y1) * .1), x2, y2, .15, .08))));
    }
    return m;
  }
}
