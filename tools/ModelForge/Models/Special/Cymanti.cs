using ModelForge.Kit;
using static ModelForge.Kit.Paints;
using static ModelForge.Kit.Shapes;
using static ModelForge.Models.Heads;
using static ModelForge.Models.Parts;
using static ModelForge.Models.Special.Handiwork;
using static ModelForge.Models.Units;

namespace ModelForge.Models.Special;

/// <summary>
/// What lies beneath. The largest living thing in the world is a mushroom. It's older than everybody on this board, it's under every tile of it, and it has
/// just noticed that there's somebody up there.
/// </summary>
public sealed class Cymanti() : Edition("cymanti") {
  // How a mushroom is made ----------------------------------------------------------------------------------------------------------------

  private static readonly Paint _stem = Cream, _root = Birch.Shade, _gill = Straw.Light;

  private static readonly (double R, double H)[] _dome = [(0, 1), (.22, .97), (.50, .84), (.78, .55), (.95, .20), (1, -.04)];

  private static double Height(double t) {
    var k = 1;
    while (k < _dome.Length - 1 && _dome[k].R < t) k++;
    return _dome[k - 1].H + ((_dome[k].H - _dome[k - 1].H) * (t - _dome[k - 1].R) / (_dome[k].R - _dome[k - 1].R));
  }

  /// <summary>A cap with gills under it and warts on it. The origin is where the stem ends.</summary>
  private static Mesh Cap(double r, double h, Paint skin, int seed = 1, int warts = 9, double wave = .10, int sides = 18, Paint? wart = null) {
    var m = Lathe(sides, skin, 0, [new(r * .22, h * .16, _gill), new(r * .66, h * .02, _gill), new(r * .965, -h * .13, _gill), .. _dome.Reverse().Select(p => new Ring(r * p.R, h * p.H, skin))]);
    m.Repaint((c, _, p) => p.Ramp == _gill.Ramp && (int)Math.Floor((Math.Atan2(c.X, c.Z) * sides / Math.Tau) + 100) % 2 == 0 ? Birch : p);
    var dice = new Dice(seed);
    for (var i = 0; i < warts; i++) {
      // One on top, some around it, and more of them further down.
      double t = i == 0 ? .06 : i < 1 + (warts / 3) ? .42 : .76, n = i == 0 ? 1 : i < 1 + (warts / 3) ? warts / 3 : warts - 1 - (warts / 3), a = ((i == 0 ? 0 : i < 1 + (warts / 3) ? i : i + .5) * Math.Tau / n) + dice.Jitter(.16), k = r * (i == 0 ? .150 : dice.Range(.095, .150));
      t += dice.Jitter(.05);
      var slope = (Height(t + .03) - Height(Math.Max(0, t - .03))) * h / (r * .06);
      var (sin, cos) = Math.SinCos(a);
      m.Add(Lathe(5, wart ?? Cream.Light, 0, (k, -k * .30), (k * .72, k * .30), (0, k * .46)).Smooth(false).Turn(dice.Range(0, 72)).Aim(new V3(-slope * sin, 1, -slope * cos).Unit).Move(sin * r * t, h * Height(t), cos * r * t));
    }
    return m.Map(p => {
      double far = Math.Sqrt((p.X * p.X) + (p.Z * p.Z)) / r, a = Math.Atan2(p.X, p.Z);
      return p + new V3(0, wave * h * far * far * far * Math.Sin((3 * a) + seed), 0);
    });
  }

  /// <summary>A small one, whole. They come up everywhere.</summary>
  private static Mesh Button(double r, double h, int seed = 1, Paint? skin = null, int warts = 5, int sides = 12) => Mesh.Of(
    Lathe(7, _stem, 0, (r * .40, 0, Cream.Shade), (r * .30, h * .30), (r * .24, h)), Cap(r, r * .74, skin ?? Tint, seed, warts, .10, sides).Lift(h - (r * .06)));

  private static V3 Way(double az, double el) { var (sa, ca) = Math.SinCos(az * Math.PI / 180); var (se, ce) = Math.SinCos(el * Math.PI / 180); return (sa * ce, se, ca * ce); }

  /// <summary>It has noticed: eyes without any white, and at the bottom of them something that glows.</summary>
  private static Mesh Stare(V3 at, double r, double size = 1, double spread = 24, double up = 3) {
    var m = new Mesh();
    foreach (var s in _sides) m.Add(Ball(.0225 * size, Ink, 10, 7).Scale(1, 1.55, .45).Tip(-up).Turn(s * spread).Move(at + (Way(s * spread, up) * r)), Ball(.0088 * size, Neon.Light, 7, 5).Scale(1, 1.2, .6).Tip(-up).Turn(s * spread).Move(at + (Way(s * (spread - 1), up + 1) * (r + (.0085 * size)))));
    return m;
  }

  /// <summary>Spores that are ready: each of them on a stalk of its own.</summary>
  private static Mesh Spores(double r, params (V3 From, V3 To)[] stalks) {
    var m = new Mesh();
    foreach (var (from, to) in stalks) m.Add(Tube([from, V3.Lerp(from, to, .55) + new V3((to.X - from.X) * -.18, .004, 0), to], [r * .42, r * .34, r * .26], Birch.Light, 5), Ball(r, Neon.Light, 8, 6).Move(to));
    return m;
  }

  private static Mesh Root(double r, params V3[] through) { var path = Curve(3, through); return Tube(path, Taper(path.Length, r, r * .82, r * .56, r * .16), _root, 7); }

  /// <summary>What is left of the egg: a torn cup around the foot.</summary>
  private static Mesh Volva(double r, double y, double h, int teeth, Paint paint, double open = 16) {
    var m = new Mesh();
    for (var i = 0; i < teeth; i++) m.Add(Plate(Petal(Math.Tau * r / teeth * 1.45, h * (i % 2 == 0 ? 1 : .76), .38), .014, i % 2 == 0 ? paint : paint.Light, .003).Tip(open).Move(0, y, r).Turn(i * 360.0 / teeth));
    return m;
  }

  /// <summary>The ring around the stem, which hangs down in folds. It makes a decent cape.</summary>
  private static Mesh Skirt(double top, double y0, double wide, double y1, Paint paint, int folds = 9) => Lathe(folds * 2, paint, 0, (wide * .90, y1 + .014, paint.Shade), (wide, y1, paint.Light), (wide * .985, y1 + .012, paint), ((wide * .55) + (top * .45), y1 + ((y0 - y1) * .58), paint), (top, y0, paint), (top * .7, y0 + .006, paint)).Map(p => {
    double t = Math.Clamp((y0 - p.Y) / (y0 - y1), 0, 1), fold = Math.Cos(folds * Math.Atan2(p.X, p.Z)), k = 1 + (.085 * t * fold);
    return new V3(p.X * k, p.Y + (.010 * t * fold), p.Z * k);
  });

  private static Mesh Trunk(double w = 1) => Mesh.Of(
    Lathe(14, _stem, .006, (.090 * w, .066, Cream.Shade), (.114 * w, .100, Cream.Shade), (.106 * w, .160), (.086 * w, .240), (.078 * w, .330), (.064, .394)), Volva(.098 * w, .062, .096, 9, Tint.Shade), Skirt(.082 * w, .358, .140 * w, .268, Tint));

  private static Mesh Feet(double x = .056) {
    var m = new Mesh();
    foreach (var s in _sides) m.Add(Tube([(s * x, .090, -.010), (s * (x + .010), .060, .040), (s * (x + .016), .052, .092)], [.036, .031, .020], _root, 7), Tube([(s * (x + .012), .056, .050), (s * (x + .046), .050, .082)], [.018, .008], _root, 5));
    return m;
  }

  /// <summary>An arm is a root that has got ideas. It comes out from under the cape.</summary>
  private static Mesh Reach(int s, V3 hand, double r = .025, double y = .262) => Mesh.Of(Tube(Curve(2, (s * .060, y, .004), (s * .136, y - .044, .030), hand), [r * 1.15, r * 1.05, r, r * .94, r * .9], _root, 7), Ball(r * 1.18, _root.Light, 8, 6).Move(hand),
    Tube([(s * .124, y - .038, .024), (s * .150, y - .074, .010)], [r * .42, r * .10], _root, 5));

  /// <summary>What comes along when something comes out of the ground.</summary>
  private static Mesh Crumb(double r, int seed, Paint paint, double flat) => Rock(r, r * flat, r * .9, 12, seed, paint);

  private static readonly V3 _neck = (0, .390, 0);

  private static Mesh Thorn(double h, Paint? paint = null) {
    var path = Curve(3, (0, -.050, 0), (0, h * .26, 0), (h * .030, h * .66, 0), (h * .145, h, 0));
    return Mesh.Of(Tube(path, Taper(path.Length, .015, .020, .0185, .012, .002), paint ?? Mud, 7).Stencil(p => p.Y - (h * .70), _ => Cream.Light), Tube([(0, .036, 0), (-.030, .050, 0), (-.052, .074, 0)], [.012, .009, .001], paint ?? Mud, 6), Tube([(0, .026, 0), (.030, .036, 0), (.050, .058, 0)], [.012, .009, .001], paint ?? Mud, 6));
  }

  // The head, on which everything depends ------------------------------------------------------------------------------------------------

  private static Mesh Face(Mesh cap) => Mesh.Of(Ball(R, _stem, 18, 12).Scale(1, .98, 1).Move(_center), Stare(_center, R), Cheeks(44, -12), cap);

  public override Mesh Head() => Face(Mesh.Of(Cap(.196, .142, Tint, 4, 11).Tip(-15).Move(0, .176, -.026), Spores(.0135, ((-.060, .300, -.050), (-.092, .372, -.036)), ((-.040, .310, -.070), (-.040, .402, -.076)), ((-.084, .282, -.070), (-.136, .330, -.080)))));

  // On the board --------------------------------------------------------------------------------------------------------------------------

  private static Mesh Warrior() {
    V3 right = (-.190, .246, .098), left = (.166, .232, .112);
    // A slice of a log. One can see how old it was, and that it had been a good year when somebody leaned on it.
    var slice = Lathe(16, Walnut, .004, (.100, -.018, Mud), (.116, -.012, Walnut), (.120, .006, Walnut.Light), (.110, .020, Tint), (.082, .023, Birch), (.064, .024, Oak.Light), (.056, .0245, Birch), (.036, .025, Oak.Light), (.029, .0255, Birch), (0, .026)).Map(p => { var a = Math.Atan2(p.X, p.Z); var k = 1 + (.035 * Math.Sin((3 * a) + 1)); return (p.X * k, p.Y, p.Z * k); }).Tip(90);
    return Mesh.Of(Stand(), Feet(), Trunk(), Reach(-1, right), Reach(1, left), Thorn(.330).Tip(-3).Roll(12).Move(right), slice.Turn(18).Tip(-4).Move(left + new V3(.016, .004, .034)), Button(.040, .034, 3, Tint.Light, 0, 10).Roll(-52).Move(left + new V3(.108, .062, .010)));
  }

  private static Mesh Shaman() {
    // The oldest part of it, as far as it remembers. It remembers the ice coming, and has seen better.
    V3 right = (-.194, .262, .094), left = (.186, .254, .110);
    var m = Mesh.Of(Stand(), Lathe(16, Tint, .006, (.150, .040, Tint.Shade), (.152, .078, Tint), (.118, .200), (.092, .310), (.066, .394, _stem)).Map(p => { double a = Math.Atan2(p.X, p.Z), t = Math.Clamp((.32 - p.Y) / .26, 0, 1), k = 1 + (.050 * t * Math.Cos(8 * a)); return (p.X * k, p.Y, p.Z * k); }));
    foreach (var (at, s) in ((V3, int)[])[(right, -1), (left, 1)]) m.Add(Tube([(s * .080, .330, 0), V3.Lerp((s * .080, .330, 0), at, .5) + new V3(0, .006, 0), V3.Lerp((s * .080, .330, 0), at, .92)], [.030, .040, .054], Tint.Shade, 9), Ball(.029, _root.Light, 8, 6).Move(at));
    // A beard of threads. Whoever wants to know how old it is may count them.
    for (var row = 0; row < 3; row++) for (var i = 0; i < 9 - row; i++) { double a = (i - ((8 - row) / 2.0)) * 15, l = (.150 - (row * .030)) * (1 - (Math.Abs(a) * .0056)); var way = Way(a, 0); m.Add(Tube([way * (.118 - (row * .010)) + new V3(0, .418 + (row * .016), .010), way * (.128 + (row * .010)) + new V3(0, .418 - (l * .5), .012), way * (.112 + (row * .012)) + new V3(0, .418 - l, .010)], [.0125, .0100, .0015], row == 1 ? Cream : Cream.Light, 5)); }
    // The staff has never been cut from anything. It's still growing.
    m.Add(Mesh.Of(Tube(Curve(3, (.006, -.216, 0), (-.012, -.06, .010), (.012, .10, -.006), (-.006, .24, .004), (.010, .330, 0)), [.0165, .016, .0155, .015, .0145, .014, .0135, .013, .0125, .012, .0115, .011, .0105], _root, 7), Tube(Curve(2, (-.010, .200, 0), (-.050, .240, .010), (-.044, .290, .010)), [.010, .008, .006, .004, .002], _root, 5), Button(.034, .030, 7, Tint, 0, 10).Roll(60).Move(-.004, .110, .006),
      Spores(.0190, ((.010, .324, 0), (.012, .430, .004)), ((.010, .324, 0), (-.046, .398, .010)), ((.010, .324, 0), (.064, .392, .006)), ((.010, .324, 0), (.020, .392, -.050)), ((.010, .324, 0), (.004, .380, .054)))).Move(right));
    // A fairy ring, for the road.
    var ring = Mesh.Of(Hoop(.052, .016, .014, Moss.Shade, null, 12), Ball(.0190, Neon.Light, 9, 6).Lift(.004));
    for (var i = 0; i < 6; i++) ring.Add(Button(.019, .022, i, i % 2 == 0 ? Tint : Tint.Light, 0, 8).Move(0, .004, .046).Turn(i * 60));
    return m.Add(Peg(.0060, .090, Birch, 0, 6).Move(left + new V3(0, .020, 0)), Peg(.0040, .100, Birch, 0, 5).Lift(-.050).Roll(90).Move(left + new V3(0, .108, 0)), ring.Tip(16).Move(left + new V3(0, .110, 0)));
  }

  private static Mesh OldFace() => Face(Lathe(18, Tint, 0, (.040, .020, _gill), (.150, .004, _gill), (.196, -.022, _gill), (.202, -.008, Tint.Light), (.176, .034, Tint), (.120, .084), (.084, .140), (.056, .200), (.030, .252, Tint.Light), (.014, .276), (0, .282)).Repaint((c, _, p) => p.Ramp == _gill.Ramp && (int)Math.Floor((Math.Atan2(c.X, c.Z) * 18 / Math.Tau) + 100) % 2 == 0 ? Birch : p)
    .Map(p => p + new V3(Math.Pow(Math.Max(0, p.Y / .28), 2) * .046, Math.Sin((3 * Math.Atan2(p.X, p.Z)) + 2) * .016 * Math.Pow(Math.Sqrt((p.X * p.X) + (p.Z * p.Z)) / .2, 3), Math.Pow(Math.Max(0, p.Y / .28), 2) * -.030)).Tip(-13).Move(0, .180, -.022));

  /// <summary>A net around an axis, with six corners in every mesh. The surface is given for a part of the way around and a part of the way up.</summary>
  /// <param name="solid">So many rows are too close to something, or too thin, to look into.</param>
  private static Mesh Net(int around, int rows, double r, Paint paint, Func<double, double, V3> at, int solid = 0) {
    var m = new Mesh();
    V3 P(int j, int k) => at(k / (2.0 * around), Math.Clamp((j + ((k + j) % 2 == 0 ? -.17 : .17)) / rows, 0, 1));
    void Strut(V3 a, V3 b, int row) {
      if ((b - a).Length < 1e-4) return;
      var tube = Tube([a, b], [r], paint, 4);
      // Where three of them meet there is a gap that shows their ends, unless there is something right behind them.
      if (row < solid) tube.Polys.RemoveAll(p => Math.Abs(p.Normal.Dot((b - a).Unit)) > .9);
      m.Add(tube);
    }
    for (var j = 0; j <= rows; j++) for (var k = 0; k < 2 * around; k++) { Strut(P(j, k), P(j, k + 1), j); if (j < rows && (k + j) % 2 == 1) Strut(P(j, k), P(j + 1, k), j); }
    return m;
  }

  /// <summary>Roots all around, as under a tree that has got up. None of them has a knee.</summary>
  private static Mesh Roots(int n, double from, double y, double reach, double r, int seed = 1, double stretch = 1, double lift = 0) {
    var (m, dice) = (new Mesh(), new Dice(seed));
    for (var i = 0; i < n; i++) {
      double a = ((i + .5) * 360 / n) + dice.Jitter(9), bend = i % 2 == 0 ? 13 : -13, k = from + ((reach - from) * dice.Range(.86, 1.04)), up = i % 3 == 0 ? lift : 0;
      V3 P(double turn, double t, double h) { var way = Way(a + turn, 0) * (from + ((k - from) * t)); return (way.X, h, way.Z * stretch); }
      var path = Curve(3, P(0, 0, y), P(bend * .5, .34, (y * .60) + up), P(bend, .68, .026 + up), P(bend * .1, 1, .004 + (up * .4)));
      m.Add(Tube(path, Taper(path.Length, r, r * .88, r * .62, r * .14), _root, 7));
      if (i % 2 == 0) m.Add(Tube([path[4], P(bend + 17, .72, .016), P(bend + 25, .92, .004)], [r * .52, r * .36, r * .08], _root, 5));
    }
    return m;
  }

  /// <summary>Along a cord they only hold on to the ground.</summary>
  private static Mesh Holds(double x, double y, double reach, double r, params double[] at) {
    var (m, dice) = (new Mesh(), new Dice(at.Length + 3));
    foreach (var s in _sides) {
      foreach (var z in at) {
        double k = x + ((reach - x) * dice.Range(.82, 1.0)), w = dice.Jitter(.030);
        var path = Curve(3, (s * x, y, z), (s * (x + ((k - x) * .42)), y * .60, z + w), (s * (x + ((k - x) * .74)), .024, z - (w * .5)), (s * k, .004, z + (w * 1.4)));
        m.Add(Tube(path, Taper(path.Length, r, r * .88, r * .60, r * .14), _root, 7));
      }
    }
    return m;
  }

  private static Mesh Hexapod() {
    // A chanterelle. It opens towards the back, so that one doesn't hear it coming; one only sees it, and then it's late.
    var horn = Lathe(18, Tint, 0, (0, -.060, _stem), (.060, -.040, _stem), (.078, .010, _stem), (.074, .080, Tint), (.086, .140), (.126, .198), (.196, .240, Tint.Light), (.206, .250, Tint.Light), (.192, .254, Tint.Shade), (.110, .206, Tint.Shade), (.050, .130, Tint.Shade), (0, .100, Tint.Shade));
    foreach (var i in Enumerable.Range(0, 12)) horn.Add(Tube([Way(i * 30, 0) * .074 + new V3(0, .030, 0), Way(i * 30, 0) * .090 + new V3(0, .140, 0), Way(i * 30, 0) * .134 + new V3(0, .196, 0), Way(i * 30, 0) * .196 + new V3(0, .234, 0)], [.004, .010, .010, .003], i % 2 == 0 ? Tint.Light : Tint.Shade, 4));
    horn.Map(p => { double a = Math.Atan2(p.X, p.Z), t = Math.Clamp((p.Y - .10) / .15, 0, 1); return p + new V3(0, Math.Sin(4 * a) * .026 * t * t, 0) + (new V3(p.X, 0, p.Z) * (.07 * t * Math.Sin((5 * a) + 1))); });
    // Six roots, and three of them are always in the air.
    var m = Mesh.Of(horn.Tip(-60).Move(0, .194, .070), Ball(.070, _stem, 12, 8).Move(0, .150, .040));
    for (var i = 0; i < 6; i++) {
      double a = 30 + (i * 60), up = i % 2 == 0 ? .046 : 0;
      V3 P(double turn, double far, double h) => (Way(a + turn, 0) * far) + new V3(0, h, .030);
      var path = Curve(3, P(0, .040, .140), P(-14, .120, .086 + up), P(-4, .204, .026 + (up * 1.2)), P(22, .270, .004 + (up * .9)));
      m.Add(Tube(path, Taper(path.Length, .034, .029, .020, .005), _root, 7), Tube([path[5], P(20, .200, .030 + up), P(34, .236, .006 + up)], [.016, .011, .002], _root, 5));
    }
    return m.Add(Stare((0, .200, .078), .073, 1.05, 27, 26), Hull(_stem, .010, (-.030, .152, .128), (.030, .152, .128), (-.022, .176, .150), (.022, .176, .150), (0, .142, .140)));
  }

  private static Mesh Raychi() {
    // A turkey tail that has let go of its tree, a long time ago and with a splash.
    const int N = 28;
    V3 Rim(int i, double k, double y) {
      double a = i * Math.Tau / N, sin = Math.Sin(a), cos = Math.Cos(a), wide = .335 * Math.Pow(Math.Abs(sin), 1.22) * Math.Sign(sin), len = (cos > 0 ? .275 : -.240) * Math.Pow(Math.Abs(cos), 1.22), wave = 1 + (.045 * Math.Sin(7 * a));
      return (wide * k * wave, y + (.034 * Math.Pow(Math.Abs(sin), 3) * k * k) + (.012 * k * k * Math.Sin((5 * a) + 1)), len * k * wave);
    }
    (double K, double Y, Paint P)[] bands = [(.30, .068, _gill), (.97, .094, _gill), (1, .104, Cream), (.90, .124, Tint.Light), (.78, .142, Tint), (.66, .160, Tint.Shade), (.55, .176, Tint.Light), (.44, .192, Tint), (.31, .210, Tint.Shade), (.17, .224, Tint)];
    var m = new Mesh();
    for (var b = 0; b + 1 < bands.Length; b++) m.Add(Loft([[.. Enumerable.Range(0, N).Select(i => Rim(i, bands[b].K, bands[b].Y))], [.. Enumerable.Range(0, N).Select(i => Rim(i, bands[b + 1].K, bands[b + 1].Y))]], bands[b].P));
    // Between two years there is nothing to see. Below the first one there is.
    m.Polys.RemoveAll(p => p.V.Length == 3 && p.Center.Y > .080);
    m.Add(Ball(.060, Tint, 10, 6).Scale(1, .5, 1).Move(0, .220, -.004));
    foreach (var s in _sides) m.Add(Tube(Curve(3, (s * .040, .132, .216), (s * .064, .150, .290), (s * .040, .150, .340)), [.022, .021, .019, .016, .013, .009, .004], Tint.Light, 7), Ball(.031, Ink, 10, 7).Scale(1, 1, .8).Move(s * .068, .178, .150), Ball(.0120, Neon.Light, 7, 5).Move(s * .070, .190, .173));
    return m.Add(Tube(Curve(4, (0, .150, -.190), (0, .150, -.310), (.034, .186, -.400), (.010, .230, -.450)), [.026, .024, .022, .020, .018, .016, .014, .012, .010, .0085, .007, .0055, .004], _root, 7), Button(.034, .034, 5, Tint.Light, 0, 10).Tip(-24).Move(.074, .186, -.060), Button(.026, .028, 6, Tint.Light, 0, 8).Tip(-10).Roll(14).Move(-.084, .180, -.020));
  }

  private static Mesh Doomux() {
    // The red cage. What is in it wants out, what is around it wants it to stay, and both of them are the same animal. If it were one.
    var m = Mesh.Of(Roots(9, .100, .130, .310, .042, 5, 1.0, .012), Lathe(14, _stem, .008, (.100, .070, Cream.Shade), (.152, .120, Cream.Shade), (.162, .190), (.140, .240), (.100, .262)).Scale(1, 1, 1.12));
    for (var i = 0; i < 9; i++) if (i != 0) m.Add(Plate(Petal(.112, .130 + (i % 2 * .030), .45), .018, i % 2 == 0 ? Cream : Cream.Shade, .004).Tip(20).Move(0, .190, .148).Turn(i * 40));
    V3 middle = (0, .372, -.034);
    m.Add(Net(6, 3, .0190, Tint, (u, v) => middle + (Way(u * 360, -58 + (v * 128)) * .186)), Ball(.078, Neon.Light, 12, 8).Move(middle), Tube([middle + new V3(0, -.150, 0), middle], [.030, .022], _root, 7));
    foreach (var (a, e, r) in ((double, double, double)[])[(20, 30, .010), (140, 0, .012), (-100, 40, .010), (-30, -30, .011)]) m.Add(Tube([middle, middle + (Way(a, e) * .128)], [.007, .004], Neon.Light, 4), Ball(r, Neon.Light, 6, 4).Move(middle + (Way(a, e) * .130)));
    m.Add(Stare((0, .170, .020), .166, 1.35, 21, 6));
    // Horns: two thorns that have grown in the right direction.
    foreach (var s in _sides) m.Add(Tube(Curve(3, (s * .110, .200, .120), (s * .176, .230, .210), (s * .150, .320, .290), (s * .122, .372, .336)), [.034, .033, .031, .028, .025, .021, .017, .012, .007, .002], Mud, 8).Stencil(p => p.Y - .290, _ => Cream.Light));
    return m;
  }

  // The chain. It isn't many: it's one, and it's still coming out of the ground -------------------------------------------------------------

  /// <summary>A bundle of threads as thick as a tree, wound like a rope.</summary>
  private static Mesh Cord(double r, params V3[] through) => Rope(r, _ => 1, Curve(3, through));

  private static Mesh Rope(double r, Func<double, double> taper, V3[] path) {
    var m = Tube(path, [.. path.Select((_, i) => r * .84 * taper(i / (path.Length - 1.0)))], Birch, 10);
    for (var strand = 0; strand < 7; strand++) {
      var (line, thick) = (new List<V3>(), new List<double>());
      for (var i = 0; i < path.Length; i++) {
        double t = i / (path.Length - 1.0), k = r * taper(t);
        var way = (path[Math.Min(i + 1, path.Length - 1)] - path[Math.Max(i - 1, 0)]).Unit;
        var side = V3.Up.Cross(way).Unit;
        var (sin, cos) = Math.SinCos((strand * Math.Tau / 7) + (t * (path[^1] - path[0]).Length * 7.5));
        line.Add(path[i] + (((side * cos) + (way.Cross(side) * sin)) * k * .74));
        thick.Add(k * .36);
      }
      m.Add(Tube([.. line], [.. thick], strand % 3 == 0 ? Birch.Light : strand % 3 == 1 ? Birch : Birch.Shade, 6));
    }
    return m;
  }

  private static Mesh Creeper() {
    var m = Mesh.Of(Cord(.132, (0, .184, -.300), (0, .198, -.160), (0, .218, -.030), (0, .262, .070), (0, .320, .140)), Holds(.080, .130, .325, .036, -.250, -.150, -.050, .040));
    foreach (var s in _sides) {
      // Two hands. It doesn't bite. It holds on, and then it waits.
      V3 palm = (s * .150, .246, .330);
      m.Add(Tube(Curve(3, (s * .100, .270, .120), (s * .196, .236, .190), (s * .206, .232, .270), palm), Taper(10, .036, .033, .028, .026), _root, 8), Ball(.030, _root, 9, 6).Move(palm));
      foreach (var (x, y, z) in ((double, double, double)[])[(-.062, .034, .060), (-.024, .050, .086), (.024, .038, .078), (-.066, -.026, .036)]) { V3 tip = palm + new V3(s * x, y, z); m.Add(Tube(Curve(2, palm, V3.Lerp(palm, tip, .55) + new V3(s * .010, .020, 0), tip), [.016, .014, .011, .007, .002], _root, 6)); }
    }
    V3 face = (0, .366, .176);
    m.Add(Ball(.150, _stem, 18, 12).Move(face), Stare(face, .150, 1.45, 25, 4), Cap(.232, .176, Tint, 8, 13).Tip(-13).Move(0, .432, .140), Spores(.0165, ((.050, .570, .070), (.080, .660, .066)), ((.070, .560, .060), (.130, .630, .030)), ((.030, .580, .060), (.030, .690, .030))));
    foreach (var (x, y, z, r, h, tip, roll, seed) in ((double, double, double, double, double, double, double, int)[])[(.010, .310, -.120, .118, .070, -10, 0, 2), (-.082, .278, -.240, .070, .050, -16, 24, 3), (.092, .270, -.225, .056, .046, -8, -30, 4)]) m.Add(Button(r, h, seed, seed == 2 ? Tint : Tint.Light, seed == 2 ? 7 : 4, 14).Tip(tip).Roll(roll).Move(x, y, z));
    return m;
  }

  private static Mesh Segment() {
    var m = Mesh.Of(Cord(.132, (0, .184, -.205), (0, .202, -.080), (0, .202, .080), (0, .184, .205)), Holds(.080, .130, .315, .034, -.160, -.050, .055, .160));
    foreach (var (x, y, z, r, h, tip, roll, seed) in ((double, double, double, double, double, double, double, int)[])[(0, .300, .010, .138, .066, -4, 0, 2), (-.092, .276, -.130, .074, .046, -14, 28, 5), (.090, .276, .132, .080, .048, 12, -26, 6), (.100, .262, -.100, .046, .040, -10, -44, 7)]) m.Add(Button(r, h, seed, seed == 2 ? Tint : Tint.Light, seed == 2 ? 8 : 4, 14).Tip(tip).Roll(roll).Move(x, y, z));
    return m;
  }

  private static Mesh Link() => Mesh.Of(Cord(.118, (0, .184, -.108), (0, .190, 0), (0, .184, .108)), Holds(.074, .126, .290, .030, -.050, .050), Button(.092, .056, 3, Tint, 5, 14).Move(.008, .274, 0), Button(.044, .036, 4, Tint.Light, 0, 10).Roll(46).Move(-.084, .244, .040));

  private static Mesh Tail() {
    var m = Rope(.118, t => 1 - (t * .80), Curve(3, (0, .172, .010), (0, .170, -.070), (0, .146, -.160), (0, .100, -.230)));
    foreach (var (x, y, z, tip) in ((double, double, double, double)[])[(-.100, .050, -.300, .010), (.020, .044, -.320, .006), (.112, .070, -.286, .026)]) m.Add(Tube(Curve(3, (x * .20, .108, -.216), (x * .66, .084, -.262), (x, y, z), (x * 1.24, tip, z - .012)), Taper(10, .024, .018, .011, .002), _root, 6));
    return m.Add(Button(.082, .050, 9, Tint, 5, 14).Tip(-12).Move(.006, .268, -.054), Button(.046, .036, 10, Tint.Light, 0, 10).Tip(-30).Move(-.020, .214, -.150));
  }

  // What grows on trees, in the air and in the dark --------------------------------------------------------------------------------------------

  /// <summary>A bracket, as they grow out of trunks: a ring for each year. It grows out of the origin, towards +Z.</summary>
  private static Mesh Bracket(double r, double thick, int seed = 0) {
    const int N = 9;
    (double K, double Y, Paint P)[] rings = [(1, 0, Cream.Light), (.88, .10, Tint.Light), (.70, .17, Tint), (.50, .24, Tint.Shade), (.32, .30, Tint), (.02, .36, Tint)];
    V3 At(int i, double k, double y) { var a = ((i / (double)N) - .5) * Math.PI; var wave = 1 + (.05 * Math.Sin((4 * a) + seed)); return (Math.Sin(a) * r * k * wave, y, (Math.Cos(a) * r * k * wave * .92) - .004); }
    var m = new Mesh();
    for (var i = 0; i < N; i++) {
      for (var b = 0; b + 1 < rings.Length; b++) m.Polys.Add(new Poly([At(i, rings[b].K, rings[b].Y * r), At(i + 1, rings[b].K, rings[b].Y * r), At(i + 1, rings[b + 1].K, rings[b + 1].Y * r), At(i, rings[b + 1].K, rings[b + 1].Y * r)], rings[b].P, false));
      m.Polys.Add(new Poly([At(i + 1, 1, 0), At(i, 1, 0), At(i, .93, -thick * .5), At(i + 1, .93, -thick * .5)], Cream, false));
      m.Polys.Add(new Poly([At(i + 1, .93, -thick * .5), At(i, .93, -thick * .5), At(i, .30, -thick * 1.7), At(i + 1, .30, -thick * 1.7)], i % 2 == 0 ? _gill : Birch, false));
    }
    // Where it has grown out of something. That something isn't always as wide as it is.
    V3[] half = [.. rings.Select(ring => At(N, ring.K, ring.Y * r))], cut = [At(N, .30, -thick * 1.7), At(N, .93, -thick * .5), .. half, .. half.Reverse().Select(p => p with { X = -p.X }), At(0, .93, -thick * .5), At(0, .30, -thick * 1.7)];
    for (var i = 0; i < cut.Length; i++) m.Polys.Add(new Poly([(0, 0, cut[0].Z), cut[(i + 1) % cut.Length], cut[i]], Cream.Shade));
    m.Polys.Add(new Poly([.. Enumerable.Range(0, N + 1).Reverse().Select(i => At(i, .30, -thick * 1.7))], _gill));
    return m;
  }

  private static Mesh Kiton() {
    // It has stood in front of a wall for so long that it is one.
    var m = Mesh.Of(Stand(), Feet(.062), Lathe(14, _stem, .006, (.096, .066, Cream.Shade), (.116, .110, Cream.Shade), (.104, .200), (.086, .320), (.078, .420)).Move(0, 0, -.030), Volva(.102, .062, .100, 9, Tint.Shade).Move(0, 0, -.030));
    V3 face = (0, .478, -.016);
    m.Add(Ball(.116, _stem, 16, 11).Move(face), Stare(face, .116, 1.02, 25, 6), Cap(.176, .116, Tint, 6, 9).Tip(-15).Move(0, .530, -.040));
    var wall = Plate([(-.120, 0), (.108, 0), (.150, .070), (.146, .200), (.168, .300), (.130, .392), (.050, .372), (-.040, .404), (-.120, .372), (-.162, .270), (-.146, .150), (-.160, .060)], .036, Walnut, .009);
    foreach (var (x, y, r, seed) in ((double, double, double, int)[])[(0, .040, .098, 0), (-.096, .098, .088, 1), (.090, .106, .092, 2), (-.010, .170, .108, 3), (.100, .238, .084, 4), (-.104, .236, .088, 5), (-.004, .306, .100, 6)]) wall.Add(Bracket(r, .020, seed).Move(x, y, .016));
    // Its arms go around the edge, and end in fingers.
    foreach (var s in _sides) {
      m.Add(Tube(Curve(3, (s * .070, .330, -.020), (s * .142, .318, .010), (s * .178, .306, .064)), Taper(7, .029, .026, .022), _root, 7), Ball(.0235, _root, 8, 6).Move(s * .178, .306, .064));
      foreach (var y in (double[])[-.034, 0, .034]) wall.Add(Tube(Curve(2, (s * .184, .262 + (y * .5), -.040), (s * .186, .262 + y, .004), (s * .150, .262 + (y * 1.2), .030), (s * .116, .262 + (y * 1.2), .026)), Taper(7, .0140, .0125, .0110, .0030), _root, 6));
    }
    return m.Add(wall.Tip(-5).Move(0, .046, .108));
  }

  private static Mesh Phychi() {
    // A parasol. It has waited all summer for this wind.
    var m = Mesh.Of(FlightStand(.360, .150), Lathe(12, _stem, .004, (.026, .330, Cream.Shade), (.050, .360, Cream.Shade), (.048, .420), (.040, .490), (.036, .560)), Skirt(.044, .478, .092, .424, Tint, 7));
    foreach (var (a, l) in ((double, double)[])[(10, .110), (80, .090), (150, .120), (220, .084), (300, .104)]) { var way = Way(a, 0); m.Add(Tube(Curve(3, way * .026 + new V3(0, .352, 0), way * .052 + new V3(0, .352 - (l * .5), 0), way * .038 + new V3(0, .352 - l, 0)), Taper(7, .011, .008, .002), _root, 5)); }
    V3 face = (0, .560, .004);
    m.Add(Ball(.094, _stem, 14, 10).Move(face), Stare(face, .094, .92, 26, 4), Cap(.252, .092, Tint, 12, 13, .30, 22).Tip(-12).Move(0, .612, -.020), Ball(.046, Tint.Shade, 10, 6).Scale(1, .55, 1).Move(0, .704, -.040));
    V3 right = (-.140, .452, .110), left = (.152, .470, .128);
    foreach (var (at, s) in ((V3, int)[])[(right, -1), (left, 1)]) m.Add(Tube(Curve(2, (s * .034, .450, .010), (s * .100, .424, .050), at), [.017, .016, .015, .014, .014], _root, 6), Ball(.0185, _root.Light, 7, 5).Move(at));
    m.Add(Bow(.360, _root, Neon.Light).Turn(66).Move(left + new V3(-.008, 0, -.006)), Mesh.Of(Lathe(6, Mud, 0, (.0055, -.050), (.0055, .110), (0, .170, Mud)), Ball(.0150, Neon.Light, 8, 5).Lift(.170), Plate(Petal(.036, .050), .007, Tint, .002).Lift(-.056), Plate(Petal(.036, .050), .007, Tint.Light, .002).Turn(90).Lift(-.056)).Tip(66).Turn(-22).Move(right + new V3(0, 0, -.020)));
    return m;
  }

  private static Mesh Exida() {
    // The hat thrower. Its hat leaves faster than a bullet, and that isn't a legend: it grows on dung, and somebody has measured it.
    var m = Mesh.Of(Roots(10, .110, .120, .300, .040, 8, 1.12, .010), Lathe(16, _stem, .010, (.110, .050, Cream.Shade), (.168, .100, Cream.Shade), (.176, .170), (.150, .236), (.090, .272)).Scale(1, 1, 1.18).Stencil(p => p.Y - .196 - (.016 * Math.Sin(7 * Math.Atan2(p.X, p.Z))), _ => Tint));
    foreach (var (a, t) in ((double, double)[])[(30, .118), (-46, .124), (96, .120), (150, .130), (-120, .122), (-168, .080)]) { var way = Way(a, 0); m.Add(Lathe(5, Cream.Light, 0, (.0165, -.004), (.012, .005), (0, .008)).Smooth(false).Turn(a).Aim(way + new V3(0, 1.5, 0)).Move(way.X * t, .254, way.Z * t * 1.18)); }
    m.Add(Stare((0, .140, .034), .172, 1.30, 21, 3));
    // The arm, with a bubble full of water under the hat. One doesn't want to be in front of it when it's full. It's full.
    var arm = Curve(5, (0, .220, -.070), (0, .360, -.190), (0, .520, -.215), (0, .640, -.130), (0, .690, -.010));
    m.Add(Tube(arm, Taper(arm.Length, .056, .040, .034, .034, .038, .064, .082, .060), Straw.Light, 12), Lathe(14, Tint, .005, (.040, -.008, Ink), (.088, .002, Ink), (.092, .020, Tint), (.070, .062), (.030, .082), (0, .086)).Aim((0, .42, 1)).Move(0, .688, .001), Ball(.034, Neon.Light, 9, 6).Scale(1, .5, 1).Aim((0, .42, 1)).Move(0, .728, .088));
    foreach (var (i, a, r) in ((int, double, double)[])[(8, 60, .0125), (11, -50, .0110), (12, 80, .0140), (14, -80, .0120), (6, -70, .0110)]) m.Add(Ball(r, Paints.Ice, 7, 5).Move(arm[i] + (new V3(Math.Sin(a * Math.PI / 180), .1, 0) * .040)));
    foreach (var (x, z, h, lean) in ((double, double, double, double)[])[(.100, -.110, .150, .060), (-.108, -.090, .130, -.070), (.060, -.190, .110, .040), (-.050, -.196, .140, -.030)]) m.Add(Tube(Curve(2, (x, .200, z), (x + (lean * .5), .220 + (h * .6), z - .020), (x + lean, .220 + h, z)), [.013, .012, .013, .020, .016], Straw.Light, 7), Lathe(9, Tint, 0, (.014, -.004, Ink), (.025, .004, Tint), (.014, .022), (0, .026)).Roll(-lean * 260).Move(x + lean, .220 + h, z));
    return m;
  }

  private static Mesh Mantis() {
    // An ink cap. What drips from its hat is its own ink, what drips from its blades mostly isn't.
    var m = Mesh.Of(Stand(), Feet(.050), Lathe(14, _stem, .006, (.078, .066, Cream.Shade), (.096, .096, Cream.Shade), (.086, .170), (.072, .280), (.068, .370), (.056, .420)), Volva(.082, .062, .090, 8, Tint.Shade), Skirt(.074, .392, .134, .312, Tint, 8));
    V3 face = (0, .484, .006);
    m.Add(Ball(.114, _stem, 16, 11).Move(face), Stare(face, .114, 1.05, 24, 2));
    var bell = Lathe(18, Tint, 0, (.060, .030, Ink), (.128, .000, Ink), (.146, -.012, Ink), (.150, .012, Ink.Light), (.143, .050, Tint), (.136, .130), (.118, .200), (.080, .252), (.034, .276, Cream), (0, .282, Cream));
    for (var row = 0; row < 3; row++) for (var i = 0; i < 9 - row; i++) { double a = ((i + (row * .5)) * 360 / (9 - row)) + 20, y = .062 + (row * .062), r = (double[])[.143, .134, .117] is var at ? at[row] : 0; bell.Add(Plate(Petal(.044, .058, .4), .010, row % 2 == 0 ? Cream : Tint.Light, .002).Tip(28).Move(0, y, r - .004).Turn(a)); }
    for (var i = 0; i < 10; i++) if (i is not (0 or 1 or 9)) { var way = Way(i * 36, 0) * .146; var l = .036 + (i * 7 % 4 * .013); bell.Add(Tube([way + new V3(0, .004, 0), way + new V3(0, -l, 0)], [.013, .0075], Ink, 6), Ball(.0105, Ink, 6, 5).Scale(1, 1.3, 1).Move(way + new V3(0, -l - .004, 0))); }
    m.Add(bell.Tip(-12).Move(0, .530, -.022));
    foreach (var s in _sides) {
      V3 hand = (s * .186, .300, .114);
      var blade = Mesh.Of(Plate([(-.014, .010), (.016, .010), (.040, .120), (.046, .230), (.028, .330), (-.012, .420), (.004, .320), (.008, .220), (-.004, .120)], .020, Ink, .006), Plate([(.022, .030), (.044, .120), (.051, .232), (.033, .332), (-.012, .424), (.020, .326), (.034, .230), (.030, .124)], .012, Slate.Light, .003), Peg(.0135, .074, Walnut, 0, 7).Lift(-.050), Block(.056, .014, .030, Tint, .004).Lift(.012));
      m.Add(Reach(s, hand, .026, .312), (s < 0 ? blade : blade.Scale(-1, 1, 1).Outward()).Tip(14).Roll(s * -13).Move(hand));
    }
    return m;
  }

  private static Mesh Moth() {
    // The veiled lady. She comes out of the ground in one night, all of her, and one had better not lift the veil.
    var m = Mesh.Of(Stand(), Peg(.0110, .130, Birch, 0, 7).Lift(.040), Lathe(12, Ink, .004, (.030, .150, Ink), (.078, .180, Ink), (.084, .300), (.070, .420), (.062, .500)));
    V3 At(double u, double v) { var r = .092 + (.128 * Math.Pow(1 - v, 1.35)); var way = Way(u * 360, 0); var fold = 1 + (.05 * (1 - v) * Math.Cos(u * Math.Tau * 6)); return way * (r * fold) + new V3(0, .150 + (.300 * v), 0); }
    m.Add(Net(11, 6, .0052, Cream.Light, At, 7));
    // The veil hangs from six threads that nobody sees, and that is why she stands so still.
    for (var i = 0; i < 6; i++) m.Add(Tube((Way(i * 60, 0) * .050) + new V3(0, .454, 0), (Way(i * 60, 0) * .092) + new V3(0, .451, 0), .0042, Cream.Shade, 5));
    m.Add(Tube([.. Enumerable.Range(0, 23).Select(k => At(k / 22.0, 0) + new V3(0, -.002, 0))], [.0095], Tint, 6), Tube([.. Enumerable.Range(0, 23).Select(k => At(k / 22.0, 1))], [.0110], Tint.Light, 6));
    V3 face = (0, .530, .004);
    m.Add(Ball(.098, Ink.Shade, 14, 10).Move(face));
    foreach (var s in _sides) m.Add(Ball(.0190, Neon.Light, 9, 6).Scale(1.25, .85, .5).Roll(s * 14).Tip(-6).Turn(s * 22).Move(face + (Way(s * 22, 4) * .098)));
    return m.Add(Lathe(18, Tint, 0, (.050, .026, Ink), (.128, -.016, Ink), (.150, -.030, Ink), (.156, -.014, Tint.Light), (.132, .040, Tint), (.096, .100), (.060, .142), (.030, .158, Cream), (.018, .150, Ink), (0, .146, Ink)).Map(p => p + new V3(0, Math.Sin(6 * Math.Atan2(p.X, p.Z)) * .010 * Math.Clamp((.05 - p.Y) * 14, 0, 1), 0)).Tip(-13).Move(0, .576, -.020));
  }

  private static Mesh Sprout(double k, int seed) {
    // Yesterday there was nothing here. That's what makes them so good at it.
    var m = Mesh.Of(Lathe(12, _stem, .006, (.066, .070, Cream.Shade), (.092, .110, Cream.Shade), (.094, .190), (.078, .270), (.060, .300)), Stare((0, .204, .000), .091, 1.15, 25, 3), Cap(.128, .118, Tint, seed, 0, .06, 16).Tip(-10).Move(0, .262, -.010));
    var dice = new Dice(seed);
    for (var i = 0; i < 7; i++) { double a = dice.Range(0, 6.28), t = dice.Range(.05, .62); m.Add(Crumb(.017, 40 + i + seed, i % 2 == 0 ? Mud : Mud.Shade, .8).Move(Math.Sin(a) * .128 * t, .264 + (.118 * Height(t)), (Math.Cos(a) * .128 * t) - .034)); }
    m.Add(Plate(Petal(.040, .074, .45), .007, Moss, .002).Tip(68).Turn(50 + (seed * 70)).Move(.010, .382, -.040));
    // In a hurry.
    m.Add(Tube([(-.040, .100, 0), (-.050, .060, .060), (-.050, .012, .096)], [.030, .025, .016], _root, 7), Tube([(-.050, .012, .096), (-.054, .014, .132)], [.018, .010], _root, 6), Tube([(.040, .100, 0), (.052, .062, -.056), (.054, .054, -.116)], [.030, .025, .016], _root, 7), Tube([(.054, .054, -.116), (.056, .030, -.142)], [.018, .010], _root, 6));
    foreach (var (s, hand) in ((int, V3)[])[(-1, (-.142, .200, .070)), (1, (.142, .176, .080))]) m.Add(Tube([(s * .076, .196, .010), (s * .124, .166, .030), hand], [.023, .021, .019], _root, 7), Ball(.0225, _root.Light, 7, 5).Move(hand), Thorn(.170).Scale(1, 1, 1).Tip(s < 0 ? 24 : 46).Roll(s * -14).Move(hand));
    return m.Scale(k);
  }

  private static Mesh Larva() => Mesh.Of(Stand(.235), Sprout(1.0, 1).Tip(7).Move(.052, .044, .050), Sprout(.66, 2).Tip(7).Turn(-14).Move(-.110, .044, -.110), Crumb(.036, 5, Mud, .5).Move(.110, .046, -.130), Crumb(.028, 6, Mud.Shade, .5).Move(.150, .046, -.090), Crumb(.026, 7, Mud, .5).Move(-.150, .046, .080));

  private static Mesh Egg() {
    // Every one of them begins like this, and it's the last moment at which one could have done something.
    var m = Mesh.Of(Stand(.235), Crumb(.044, 11, Moss.Shade, .4).Move(.130, .046, .096), Crumb(.036, 12, Moss, .4).Move(-.150, .046, -.100));
    V3 at = (0, .040, -.010);
    m.Add(Lathe(14, Cream, 0, (.080, 0, Cream.Shade), (.124, .050, Cream), (.134, .110, Cream), (.126, .160, Cream), (.104, .150, Ink), (0, .120, Ink)).Move(at));
    for (var i = 0; i < 9; i++) m.Add(Plate(Petal(.108, i is 0 or 8 ? .050 : .078 + (i % 3 * .020), .30), .014, i % 2 == 0 ? Cream : Cream.Light, .003).Tip(i is 0 or 8 ? 40 : 14).Move(0, .150, .122).Turn((i * 40) + 20).Move(at));
    m.Add(Ball(.106, Ink.Shade, 14, 9).Move(at + new V3(0, .206, 0)), Cap(.126, .118, Tint, 14, 9, .04, 16).Tip(-12).Move(at + new V3(0, .264, -.008)));
    foreach (var s in _sides) m.Add(Ball(.0190, Neon.Light, 9, 6).Scale(1, 1.15, .5).Turn(s * 21).Move(at + new V3(0, .218, 0) + (Way(s * 21, 4) * .107)));
    foreach (var (x, z, r, seed) in ((double, double, double, int)[])[(-.142, .064, .066, 1), (.146, -.060, .074, 2), (.092, .142, .046, 3), (-.074, -.156, .054, 4)]) {
      m.Add(Lathe(12, Cream, 0, (r * .62, 0, Cream.Shade), (r * .96, r * .50, Cream), (r, r * .95), (r * .80, r * 1.50), (r * .40, r * 1.86), (0, r * 1.96)).Move(x, .042, z));
      for (var i = 0; i < 6; i++) { double a = (i * 60) + (seed * 17), e = i % 2 == 0 ? 20 : 48; m.Add(Lathe(5, Tint, 0, (r * .20, -r * .05), (r * .13, r * .08), (0, r * .11)).Smooth(false).Aim(Way(a, e)).Move((Way(a, e) * r * .99) + new V3(x, .042 + (r * .95), z))); }
    }
    return m;
  }

  private static Mesh Boomchi() {
    // A puffball in its last week. It isn't angry. It's full.
    V3 middle = (0, .262, 0);
    var m = Mesh.Of(Ball(.186, Birch.Light, 18, 12).Scale(1.04, 1, 1).Move(middle));
    var dice = new Dice(21);
    foreach (var (a, e, k) in ((double, double, double)[])[(0, 62, 1), (62, 40, 1), (-62, 40, 1), (118, 46, 1), (-118, 46, 1), (180, 34, 1.05), (90, 0, .92), (-90, 0, .92), (146, -4, .9), (-146, -4, .9), (180, 78, .8), (56, -26, .7), (-56, -26, .7)]) {
      var spot = Lathe(5 + (int)dice.Range(0, 2.99), Tint, .003, (.066 * k, -.010), (.060 * k, .010), (.036 * k, .018)).Smooth(false).Scale(dice.Range(.82, 1.16), 1, dice.Range(.82, 1.16)).Turn(dice.Range(0, 72)).Aim(Way(a, e)).Move(new V3(Way(a, e).X * .191, Way(a, e).Y * .184, Way(a, e).Z * .184) + middle);
      m.Add(spot);
    }
    // The face of somebody who shouldn't have had the last one.
    foreach (var s in _sides) m.Add(Ball(.034, Snow, 12, 8).Scale(1, 1.1, .5).Turn(s * 21).Move(middle + new V3(0, .010, 0) + (Way(s * 21, 6) * .184)), Ball(.0150, Ink, 8, 6).Scale(1, 1.1, .5).Turn(s * 19).Move(middle + new V3(0, .010, 0) + (Way(s * 19, 5) * .2000)), Block(.072, .018, .024, Ink, .004).Roll(s * 20).Turn(s * 21).Move(middle + new V3(0, .058, 0) + (Way(s * 20, 10) * .180)), Ball(.032, Rose, 9, 6).Scale(1, .75, .35).Turn(s * 45).Move(middle + (Way(s * 45, -12) * .186)));
    m.Add(Block(.086, .030, .020, Ink, .006).Move(middle + new V3(0, -.062, .176)));
    for (var i = -1; i <= 1; i++) m.Add(Block(.024, .022, .014, Cream.Light, .003).Move(middle + new V3(i * .026, -.062, .184)));
    // Where it'll happen.
    m.Add(Lathe(9, Birch, .003, (.060, -.020), (.034, .022), (.030, .050, Birch.Shade), (.040, .068, Neon.Light), (.022, .062, Neon.Light), (0, .052, Neon.Light)).Move(middle + new V3(0, .186, 0)), Spores(.0120, ((0, .488, 0), (.044, .566, .010)), ((0, .488, 0), (-.030, .586, -.006)), ((0, .488, 0), (.010, .546, .040))));
    foreach (var s in _sides) {
      m.Add(Root(.030, (s * .110, .130, .030), (s * .150, .070, .050), (s * .160, .020, .080)), Hull(_root.Light, .004, (s * .130, .000, .040), (s * .190, .000, .040), (s * .104, .000, .160), (s * .220, .000, .150), (s * .160, .000, .180), (s * .160, .026, .060)));
      m.Add(Root(.026, (s * .100, .130, -.060), (s * .140, .070, -.090), (s * .150, .020, -.070)), Hull(_root.Light, .004, (s * .124, .000, -.100), (s * .176, .000, -.100), (s * .110, .000, -.010), (s * .200, .000, -.016), (s * .150, .022, -.080)));
      m.Add(Tube(Curve(2, (s * .176, .240, .020), (s * .216, .190, .070), (s * .206, .160, .130)), [.025, .023, .021, .018, .012], _root, 7));
    }
    return m;
  }

  // On the water, everything is upside down -----------------------------------------------------------------------------------------------

  /// <summary>A cap that swims on its back. The gills are the deck, and the bow is where it bends up.</summary>
  private static Mesh Bowl(double r, double stretch, double rim, double deep, Paint skin, double bow = .05, int warts = 0, int seed = 1, bool face = false) {
    const int SIDES = 22;
    var m = Lathe(SIDES, skin, 0, (0, -deep, skin.Shade), (r * .46, -deep * .84, skin.Shade), (r * .84, -deep * .16, skin), (r * .985, rim * .62, skin), (r, rim, Cream.Light), (r * .955, rim + .012, Cream), (r * .90, rim - .006, _gill), (r * .22, rim * .42, _gill), (0, rim * .42, _gill));
    m.Repaint((c, _, p) => p.Ramp == _gill.Ramp && (int)Math.Floor((Math.Atan2(c.X, c.Z) * SIDES / Math.Tau) + 100) % 2 == 0 ? Birch : p);
    for (var i = 0; i < warts; i++) { double a = face ? 46 + ((i + .5) * 268 / warts) : (i + .5) * 360 / warts, k = i % 2 == 0 ? .020 : .015; var way = Way(a, 0); m.Add(Lathe(5, Cream.Light, 0, (k, -k * .3), (k * .7, k * .3), (0, k * .45)).Smooth(false).Turn(i * 31).Aim(way + new V3(0, -.42, 0)).Move(way * r * (i % 2 == 0 ? .945 : .915) + new V3(0, rim * (i % 2 == 0 ? .44 : .16), 0))); }
    return m.Map(p => { double t = p.Z / r, a = Math.Atan2(p.X, p.Z), far = Math.Sqrt((p.X * p.X) + (p.Z * p.Z)) / r; return new V3(p.X * (1 - (.20 * Math.Max(0, t) * Math.Max(0, t))), p.Y + (Math.Clamp((p.Y + deep) / (rim + deep), 0, 1) * ((bow * Math.Pow(Math.Max(0, t), 2)) + (bow * .4 * Math.Pow(Math.Max(0, -t), 2)) + (.008 * far * Math.Sin((5 * a) + seed)))), p.Z * stretch); });
  }

  /// <summary>Its stem, which is the mast. The ring is where the lookout stands, and what's left of the egg is on top.</summary>
  private static Mesh Pole(double h, double r, Paint cup) => Mesh.Of(Lathe(9, _stem, .003, (r * 1.25, 0, Cream.Shade), (r, h * .16), (r * .86, h * .72), (r * 1.10, h * .86), (r * 1.55, h * .96, Cream.Shade), (r * .8, h * 1.02, Cream.Shade)), Volva(r * 1.15, h * .88, r * 3.0, 7, cup, 26));

  private static Mesh Crew(double k) => Mesh.Of(Lathe(14, _stem, .006, (.108, .000, Cream.Shade), (.114, .070, Cream.Shade), (.100, .160), (.084, .270), (.064, .352)), Volva(.106, .010, .100, 9, Tint.Shade, 10), Skirt(.084, .318, .142, .228, Tint), Reach(-1, (-.120, .170, .112), .026, .224), Reach(1, (.120, .170, .112), .026, .224)).Scale(k);

  private static Mesh Raft() {
    // A piece of bark, and everything that thought it would stay on land.
    var m = Mesh.Of(Plate([(-.130, -.250), (.060, -.262), (.180, -.220), (.196, -.060), (.180, .100), (.196, .210), (.080, .256), (-.090, .240), (-.190, .200), (-.176, .040), (-.196, -.120)], .060, Walnut, .012).Tip(-90).Lift(.052));
    for (var i = 0; i < 4; i++) m.Add(Tube([(-.130 + (i * .088), .082, -.220 + (i % 2 * .030)), (-.140 + (i * .090), .086, 0), (-.124 + (i * .086), .082, .200 - (i % 3 * .020))], [.012, .016, .011], Walnut.Light, 5));
    foreach (var (x, z, a, r) in ((double, double, double, double)[])[(-.180, .090, -90, .090), (-.180, -.070, -90, .076), (.182, .010, 90, .086), (.176, -.150, 90, .070)]) m.Add(Bracket(r, .018, (int)(r * 900)).Turn(a).Move(x, .044, z));
    m.Add(Button(.050, .046, 3, Tint, 4, 12).Move(-.130, .080, .170), Button(.034, .036, 4, Tint.Light, 0, 10).Move(-.084, .080, .206), Spores(.0125, ((.150, .084, .170), (.158, .150, .176)), ((.150, .084, .170), (.186, .130, .186)), ((.150, .084, .170), (.126, .136, .190))));
    m.Add(Pole(.500, .0190, Tint.Light).Move(0, .080, -.176), Yard(.34).Move(0, .500, -.158), Sail(.30, .230, .055, Tint, (u, _) => Math.Abs(u) < .26, Tint.Light).Move(0, .270, -.148), Pennant(.12, .07).Move(.006, .610, -.176), Peg(.008, .12, _root, 0, 6).Move(0, .560, -.176));
    V3 hand = (-.092, .222, .174), way = new V3(-.150, -.200, .046).Unit;
    return m.Add(Crew(.76).Move(0, .084, .088), Tube(hand - (way * .070), hand + (way * .290), .0105, _root, 7), Plate([(-.016, -.010), (.016, -.010), (.034, .050), (.026, .115), (-.026, .115), (-.034, .050)], .016, Moss, .005).Aim(way).Move(hand + (way * .280)));
  }

  private static Mesh Scout() {
    var m = Mesh.Of(Bowl(.140, 2.05, .104, .050, Tint, .070, 10, 2), Pole(.560, .0180, Tint.Light).Move(0, .046, -.080));
    m.Add(Mesh.Of(Plate([(.020, .010), (.100, -.006), (.190, .014), (.290, .066), (.262, .170), (.186, .290), (.100, .390), (.020, .452)], .018, Tint, .006), Tube([(.020, .020, .010), (.140, .070, .012), (.284, .072, .010)], [.008, .007, .003], Tint.Light, 5), Tube([(.020, .110, .010), (.130, .180, .012), (.232, .200, .010)], [.007, .006, .003], Tint.Light, 5), Tube([(.020, .220, .010), (.090, .290, .012), (.150, .310, .010)], [.007, .006, .003], Tint.Light, 5)).Turn(62).Move(0, .170, -.080).Wind(_ => .18));
    m.Add(Tube((0, .180, -.080), (.1450, .225, -.3527), .0115, _root, 6), Pennant(.16, .075).Turn(35).Move(0, .660, -.080), Peg(.007, .10, _root, 0, 6).Move(0, .600, -.080));
    return m.Add(Spores(.0190, ((0, .150, .250), (0, .250, .316)), ((0, .150, .250), (.036, .220, .310)), ((0, .150, .250), (-.036, .216, .306))), Crew(.64).Move(0, .058, .060));
  }

  private static Mesh Juggernaut() {
    var m = Mesh.Of(Bowl(.232, 1.76, .184, .055, Tint, .110, 12, 3, true));
    // The mast is its own stem. Nobody has built this ship; it was asked to come.
    m.Add(Pole(.560, .0340, Tint.Light).Move(0, .080, -.066), Yard(.50, .015).Move(0, .560, -.036), Sail(.47, .240, .078, Tint, (u, _) => Math.Abs(u) < .26, Tint.Light).Move(0, .316, -.026), Peg(.010, .12, _root, 0, 6).Move(0, .620, -.066), Pennant(.18, .09).Move(.006, .690, -.066));
    // The castle at the stern, with everybody at home.
    foreach (var (x, z, r, h, seed) in ((double, double, double, double, int)[])[(0, -.270, .135, .200, 4), (-.120, -.200, .080, .120, 5), (.122, -.196, .086, .140, 6)]) {
      m.Add(Lathe(10, _stem, .004, (r * .62, 0, Cream.Shade), (r * .52, h * .30), (r * .46, h)).Move(x, .130, z), Cap(r, r * .74, seed == 4 ? Tint : Tint.Light, seed, 7, .10, 16).Move(x, .130 + h - .008, z));
      m.Add(Block(r * .26, r * .34, .014, Neon.Light, .003).Move(x, .130 + (h * .60), z + (r * .50)), Block(r * .26, r * .34, .014, Neon.Light, .003).Move(x, .130 + (h * .60), z - (r * .50)));
    }
    foreach (var s in _sides) {
      m.Add(Spores(.0190, ((s * .150, .186, .180), (s * .170, .290, .190)), ((s * .150, .186, .180), (s * .200, .260, .200)), ((s * .150, .186, .180), (s * .130, .270, .216))));
      // It has eyes, of course. It wants to know where it's going.
      m.Add(Ball(.034, Ink, 11, 8).Scale(1, 1.45, .55).Turn(s * 32).Move(s * .078, .112, .342), Ball(.0130, Neon.Light, 8, 6).Turn(s * 32).Move(s * .084, .122, .360));
    }
    // Behind it, the roots that it had when it still stood somewhere.
    foreach (var (x, l) in ((double, double)[])[(-.110, .10), (-.040, .14), (.036, .12), (.106, .15)]) m.Add(Tube(Curve(3, (x, .040, -.330), (x * 1.3, .020, -.390), (x * 1.1, .006, -.390 - (l * .5)), (x * 1.6, .020, -.390 - l)), Taper(10, .030, .024, .016, .004), _root, 6));
    return m.Add(Crew(.62).Move(0, .110, .206));
  }

  private static Mesh Dinghy() {
    // Two eyes under a hat, in another hat.
    var m = Mesh.Of(Bowl(.186, 1.16, .086, .050, Tint, .030, 9, 4), Lathe(12, Ink, .006, (.082, .030, Ink), (.094, .070, Ink), (.080, .150), (.060, .200)));
    V3 face = (0, .206, .004);
    m.Add(Ball(.082, Ink.Shade, 12, 9).Move(face), Cap(.146, .112, Tint.Shade, 5, 0, .10, 16).Tip(-12).Move(0, .240, -.016));
    foreach (var s in _sides) {
      m.Add(Ball(.0160, Neon.Light, 8, 6).Scale(1.2, .85, .5).Roll(s * 14).Turn(s * 22).Move(face + (Way(s * 22, 2) * .083)));
      V3 hand = (s * .150, .146, .070), way = new V3(s * .210, -.160, .050).Unit;
      m.Add(Tube([(s * .070, .140, .010), (s * .120, .130, .040), hand], [.022, .020, .018], _root, 7), Tube(hand - (way * .050), hand + (way * .180), .0085, _root, 6), Plate([(-.014, -.010), (.014, -.010), (.030, .040), (.022, .090), (-.022, .090), (-.030, .040)], .013, Moss, .004).Aim(way).Move(hand + (way * .170)));
    }
    return m.Add(Peg(.0085, .250, _root, 0, 6).Move(0, .060, -.140), Banner(.120, .080).Move(.004, .230, -.140), Ball(.012, Neon.Light, 7, 5).Move(0, .318, -.140));
  }

  private static Mesh Pirate() {
    var m = Mesh.Of(Bowl(.164, 1.82, .124, .050, Ink.Light, .080, 0, 6).Repaint((_, _, p) => p.Ramp == Cream.Ramp ? Tint.Light : p.Ramp == Birch.Ramp ? Tint.Shade : p.Ramp == _gill.Ramp ? Tint : p).Stencil(p => p.Y < .108 ? .030 - Math.Abs(p.Y - .070 - (.080 * Math.Pow(Math.Max(0, p.Z / .30), 2) * .6)) : -1, p => p.Ramp == Ink.Ramp ? Tint : p), Pole(.580, .0200, Ink.Light).Repaint((_, _, p) => p.Ramp == Cream.Ramp ? Ink.Light : p).Move(0, .054, -.110));
    m.Add(Yard(.38).Repaint(Ink.Light).Move(0, .590, -.092), Sail(.36, .270, .075, Ink).Move(0, .320, -.086), Peg(.008, .12, Ink.Light, 0, 6).Move(0, .640, -.110), Pennant(.17, .085).Move(.006, .690, -.110));
    // What one sees of it, when one sees it.
    var sign = Mesh.Of(Plate([(-.074, .000), (.074, .000), (.066, .034), (.036, .066), (0, .076), (-.036, .066), (-.066, .034)], .016, Neon, .003), Plate([(-.034, -.006), (.034, -.006), (.028, -.066), (-.028, -.066)], .016, Neon, .003));
    foreach (var s in _sides) sign.Add(Lathe(9, Ink, 0, (.0105, 0), (.0105, .011)).Scale(1, 1, 1.4).Tip(90).Move(s * .014, -.030, 0), Lathe(9, Ink, 0, (.0090, 0), (.0090, .011)).Tip(90).Move(s * .034, .032, 0));
    m.Add(sign.Move(0, .166, 0).OnSail(.36, .270, .075).Move(0, .320, -.086));
    foreach (var (x, z, r, h) in ((double, double, double, double)[])[(0, .050, .090, .150), (-.066, .130, .052, .100), (.070, .118, .056, .112)]) { m.Add(Lathe(8, Ink.Light, 0, (r * .50, 0), (r * .40, h)).Move(x, .060, z), Cap(r, r * .80, Ink.Light, 3, 5, .10, 14, Tint).Tip(-10).Move(x, .060 + h - .006, z)); foreach (var s in _sides) m.Add(Ball(r * .120, Neon.Light, 7, 5).Move(x + (s * r * .20), .060 + (h * .72), z + (r * .40))); }
    return m.Add(Spores(.0190, ((0, .170, .280), (0, .270, .330)), ((0, .170, .280), (.036, .240, .326)), ((0, .170, .280), (-.036, .236, .322))));
  }

  private static Mesh Island() {
    // Sailors like to land here. It's green, it's quiet, and there are houses. It lets them.
    var m = Mesh.Of(Lathe(24, Tint, 0, (.200, -.050, _gill), (.400, -.020, _gill), (.440, .010, Cream.Light), (.446, .034, Tint), (.420, .092), (.350, .150), (.250, .192, Moss.Shade), (.150, .214, Moss), (.060, .224, Moss), (0, .226, Moss)).Map(p => { double a = Math.Atan2(p.X, p.Z), far = Math.Sqrt((p.X * p.X) + (p.Z * p.Z)) / .446, k = 1 + (.030 * Math.Sin((5 * a) + 1)); return (p.X * k, p.Y + (.014 * far * far * Math.Sin((3 * a) + 2)), p.Z * k); }));
    (double R, double Y)[] shore = [(.250, .192), (.350, .150), (.420, .092), (.446, .034)];
    foreach (var (a, t, k) in ((double, double, double)[])[(44, .62, .034), (78, .30, .026), (104, .66, .036), (138, .34, .028), (170, .70, .034), (206, .36, .026), (238, .64, .034), (276, .32, .028), (306, .62, .032)]) {
      var at = (int)(t * 3);
      var (low, high) = (shore[at], shore[at + 1]);
      double f = (t * 3) - at, far = low.R + ((high.R - low.R) * f), y = low.Y + ((high.Y - low.Y) * f);
      m.Add(Lathe(5, Cream.Light, 0, (k, -k * .3), (k * .74, k * .34), (0, k * .50)).Smooth(false).Turn(a).Aim((Way(a, 0) * (low.Y - high.Y)) + new V3(0, high.R - low.R, 0)).Move(Way(a, 0) * far * (1 + (.030 * Math.Sin((5 * a * Math.PI / 180) + 1))) + new V3(0, y, 0)));
    }
    // The front, which nobody has looked at closely enough.
    foreach (var s in _sides) {
      m.Add(Ball(.044, Ink, 12, 8).Scale(1.2, .85, .6).Tip(-20).Turn(s * 17).Move(Way(s * 17, 0) * .424 + new V3(0, .062, 0)), Ball(.0165, Neon.Light, 8, 6).Tip(-20).Turn(s * 16).Move(Way(s * 16, 0) * .450 + new V3(0, .068, 0)), Hull(Tint.Light, .006, Way(s * 8, 0) * .400 + new V3(0, .096, 0), Way(s * 27, 0) * .400 + new V3(0, .110, 0), Way(s * 9, 0) * .456 + new V3(0, .078, 0), Way(s * 26, 0) * .456 + new V3(0, .092, 0), Way(s * 17, 0) * .410 + new V3(0, .124, 0)));
      foreach (var (z, reach) in ((double, double)[])[(.170, .10), (-.190, .08)]) m.Add(Tube(Curve(3, (s * .330, .010, z), (s * .420, .040, z + .030), (s * (.420 + reach), -.010, z + .020)), Taper(7, .030, .026, .012), _root, 7));
    }
    // The village.
    foreach (var (x, z, r, h, seed) in ((double, double, double, double, int)[])[(-.030, -.110, .150, .300, 4), (.150, -.030, .092, .140, 5), (-.180, .040, .084, .120, 6), (.080, -.210, .070, .110, 7)]) {
      m.Add(Lathe(10, _stem, .004, (r * .60, 0, Cream.Shade), (r * .46, h * .30), (r * .40, h)).Move(x, .206 - (((x * x) + (z * z)) * .5), z), Cap(r, r * .74, seed % 2 == 0 ? Tint : Tint.Light, seed, seed == 4 ? 9 : 5, .10, 16).Move(x, .206 - (((x * x) + (z * z)) * .5) + h - .008, z));
      m.Add(Block(r * .24, r * .32, .012, GlowWindow, .003).Move(x, .206 + (h * .56), z + (r * .43)), Cities.Arch(r * .34, r * .54, Walnut, Mud).Move(x, .200, z + (r * .52)));
    }
    // One of the houses isn't one: the puffball in front points at the horizon.
    m.Add(Mesh.Of(Ball(.086, Birch.Light, 14, 9), Lathe(10, Birch, .004, (.060, .050), (.050, .110), (.060, .140, Tint), (.064, .156, Tint), (.042, .154, Ink), (0, .130, Ink)), Ball(.036, Neon.Light, 9, 6).Lift(.142)).Tip(52).Move(.020, .262, .130));
    return m.Add(Peg(.0100, .380, _root, 0, 7).Move(.190, .180, -.130), Banner(.170, .110).Move(.196, .440, -.130), Ball(.015, Neon.Light, 8, 5).Move(.190, .566, -.130));
  }

  private static Mesh Explorer() {
    // The basket belonged to somebody who went looking for mushrooms. He has found them.
    var m = Mesh.Of(Lathe(14, _stem, .006, (.092, .050, Cream.Shade), (.114, .090, Cream.Shade), (.106, .160), (.086, .240), (.078, .330), (.064, .394)), Volva(.098, .050, .096, 9, Tint.Shade), Skirt(.082, .358, .140, .268, Tint), Reach(-1, (-.176, .236, .116)), Reach(1, (.150, .262, .124)));
    foreach (var s in _sides) m.Add(Tube([(s * .054, .080, -.010), (s * .064, .030, .030), (s * .068, .018, .090)], [.036, .031, .018], _root, 7), Tube([(s * .066, .024, .040), (s * .104, .012, .078)], [.018, .007], _root, 5));
    m.Add(Tube(Curve(3, (-.172, .010, .150), (-.186, .160, .128), (-.170, .320, .116), (-.186, .500, .100), (-.150, .560, .090)), Taper(13, .015, .0145, .014, .013, .010), _root, 7), Spores(.0170, ((-.150, .556, .090), (-.150, .616, .096)), ((-.150, .556, .090), (-.106, .596, .094))));
    // Woven, with a handle, a napkin, and a very small knife.
    V3 at = (0, .200, -.158);
    var basket = Mesh.Of(Lathe(14, Straw.Shade, 0, (.074, -.060), (.084, -.030, Straw), (.090, .000, Straw.Shade), (.096, .030, Straw), (.102, .056, Oak.Light), (.106, .066, Oak.Light), (.092, .068, Mud), (0, .050, Mud)).Smooth(false), Tube([.. Enumerable.Range(0, 9).Select(i => { var (sin, cos) = Math.SinCos(i * Math.PI / 8); return new V3(cos * .098, .060 + (sin * .120), 0); })], [.0085], Oak.Light, 6));
    basket.Add(Hull(Tint.Light, .004, (.040, .070, -.090), (.100, .070, -.030), (.066, .080, -.066), (.090, .010, -.092), (.112, .012, -.050), (.118, -.030, -.090)), Button(.052, .050, 5, Tint, 5, 12).Roll(14).Move(-.036, .056, .010), Button(.036, .040, 6, Tint.Light, 0, 10).Roll(-20).Move(.036, .056, .026), Button(.030, .034, 7, Tint, 0, 10).Tip(-20).Move(.004, .056, -.044));
    m.Add(basket.Move(at));
    foreach (var s in _sides) m.Add(Tube(Curve(3, (s * .070, .190, -.110), (s * .094, .330, -.060), (s * .088, .330, .054), (s * .078, .214, .094)), [.0095], Mud, 5));
    return m;
  }

  public override IEnumerable<Figure> Cast() => [
    new("warrior", Warrior(), _neck), new("shaman", Mesh.Of(Shaman(), OldFace().Move(0, .392, 0))), new("hexapod", Hexapod()), new("raychi", Raychi()), new("doomux", Doomux()),
    new("centipede", Creeper()), new("segment", Segment()), new("link", Link()), new("tail", Tail()),
    new("kiton", Kiton()), new("phychi", Phychi()), new("exida", Exida()), new("mantis", Mantis()), new("moth", Moth()), new("larva", Larva()), new("insect_egg", Egg()),
    new("boomchi", Boomchi()), new("living_island", Island()), new("raft", Raft(), (0, .352, .060), .80), new("scout", Scout(), (0, .286, .060), .64), new("juggernaut", Juggernaut(), (0, .322, .170), .60), new("dinghy", Dinghy()), new("pirate", Pirate()),
    new("explorer", Explorer(), _neck),
  ];

  // At home -------------------------------------------------------------------------------------------------------------------------------

  public override Mesh Hall() {
    // A morel. Every room has a window, no room has a corner, and the tenants on the ninth floor say that it's still growing.
    var m = Mesh.Of(Lathe(12, Moss.Shade, .008, (.200, 0, Mud), (.194, .018, Moss.Shade), (.120, .034, Moss), (0, .036, Moss)).Smooth(false), Lathe(14, _stem, .006, (.112, .020, Cream.Shade), (.086, .070), (.074, .160), (.080, .220)));
    V3 At(double u, double v, double r) { double y = .200 + (.330 * v), k = Math.Sin(Math.PI * (.16 + (v * .80))); return Way(u * 360, 0) * (r * Math.Pow(k, .72)) + new V3(0, y, 0); }
    m.Add(Lathe(16, Mud.Shade, 0, [.. Enumerable.Range(0, 11).Select(i => { var p = At(0, i / 10.0, .118); return new Ring(i is 0 or 10 ? 0.0001 : p.Z, p.Y, Mud.Shade); })]), Net(8, 5, .0150, Tint, (u, v) => At(u, v, .131), 4), Cone(.036, .060, Tint, 8).Move(0, .512, 0));
    // Somebody is always up.
    for (var j = 0; j < 5; j++) for (var i = 0; i < 8; i++) if ((i * 3 + (j * 5)) % 4 != 0) { var u = (i + (j % 2 == 0 ? 0 : .5)) / 8; m.Add(Drop(.0230, GlowWindow, 6, 1, .30, back: j == 4).Scale(1, 1.2, 1).Turn(u * 360).Move(At(u, (j + .5) / 5, .1195))); }
    // Up the stairs, which are brackets, and past the neighbors.
    foreach (var (a, y, r) in ((double, double, double)[])[(100, .060, .062), (140, .096, .058), (180, .130, .054), (222, .164, .050)]) m.Add(Bracket(r, .014, (int)a).Move(0, 0, .070).Turn(a).Lift(y));
    m.Add(Cities.Arch(.062, .100, Walnut, Tint.Light).Move(0, .026, .098).Turn(45));
    foreach (var (x, z, r, h, seed) in ((double, double, double, double, int)[])[(.146, -.082, .076, .110, 4), (-.090, .150, .070, .090, 5), (-.150, -.070, .062, .140, 6), (.158, .076, .042, .050, 7), (.040, -.164, .050, .070, 8)]) {
      m.Add(Button(r, h, seed, seed % 2 == 0 ? Tint : Tint.Light, 6, 14).Move(x, .024, z));
      if (seed < 7) m.Add(Block(.018, .024, .010, GlowWindow, .002).Turn(45).Move(x + (r * .24), .024 + (h * .55), z + (r * .24)));
    }
    return m.Add(Spores(.0130, ((.060, .018, .176), (.066, .100, .180)), ((.060, .018, .176), (.094, .080, .184)), ((-.176, .018, .040), (-.186, .092, .046))));
  }

  public override Mesh House() {
    // It grew. That the door is where a door should be is only good manners.
    var m = Mesh.Of(Lathe(10, Moss.Shade, .006, (.116, 0, Mud), (.112, .014, Moss.Shade), (0, .022, Moss)).Smooth(false), Lathe(12, _stem, .005, (.084, .012, Cream.Shade), (.078, .050), (.062, .120), (.060, .150)), Cap(.122, .112, Tint, 3, 9, .10, 16).Move(0, .138, 0));
    m.Add(Cities.Arch(.044, .076, Walnut, Mud).Move(0, .014, .074), Block(.026, .030, .012, GlowWindow, .003).Turn(90).Move(.066, .092, 0), Block(.026, .030, .012, GlowWindow, .003).Turn(90).Move(-.066, .092, 0));
    // The chimney is a neighbor.
    return m.Add(Tube([(.040, .200, -.030), (.052, .262, -.040), (.044, .300, -.040)], [.014, .012, .011], _stem, 7), Cap(.032, .024, Tint.Light, 2, 0, .1, 10).Move(.044, .298, -.040), Button(.030, .032, 4, Tint, 0, 10).Move(-.084, .016, .058), Button(.022, .024, 5, Tint.Light, 0, 8).Move(-.054, .016, .088));
  }
}
