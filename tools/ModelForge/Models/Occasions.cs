using ModelForge.Kit;
using static ModelForge.Kit.Paints;
using static ModelForge.Kit.Shapes;

namespace ModelForge.Models;

/// <summary>What comes out of the drawer on some days of the year, to dress the table. Everything looks towards +Z.</summary>
public static class Occasions {
  public static IEnumerable<Model> All() {
    // Winter
    yield return new Model("occasions/fir", Fir()) { Reach = .22, Wash = .75 };
    yield return new Model("occasions/fir_lights", FirLights()) { Grounded = false, Wash = 0 };
    yield return new Model("occasions/gift", Gift()) { Reach = .2 };
    yield return new Model("occasions/gift_lid", GiftLid()) { Grounded = false, Reach = .16 };
    yield return new Model("occasions/parcel", Parcel()) { Reach = .2 };
    yield return new Model("occasions/candy_cane", CandyCane());
    yield return new Model("occasions/gingerbread", Gingerbread()) { Reach = .16 };
    yield return new Model("occasions/winter_mug", WinterMug());
    yield return new Model("occasions/holly", Holly()) { Reach = .12 };
    // New Year
    yield return new Model("occasions/clock", Clock()) { Reach = .2, Wash = .7 };
    yield return new Model("occasions/clock_hand", ClockHand()) { Grounded = false, Wash = 0 };
    yield return new Model("occasions/goblet", Goblet()) { Reach = .2 };
    yield return new Model("occasions/party_hat", PartyHat()) { Grounded = false, Wash = .4 };
    yield return new Model("occasions/streamer", Streamer()) { Reach = .14 };
    yield return new Model("occasions/scraps", Scraps()) { Wash = .3 };
    // Halloween
    yield return new Model("occasions/pumpkin", PumpkinBody()) { Reach = .24 };
    yield return new Model("occasions/pumpkin_light", PumpkinLight()) { Grounded = false, Wash = 0 };
    yield return new Model("occasions/gourd", Gourd()) { Reach = .2 };
    yield return new Model("occasions/witch_hat", WitchHat()) { Grounded = false, Wash = .6 };
    yield return new Model("occasions/sweet", Sweet()) { Wash = .5 };
    yield return new Model("occasions/spider", Spider()) { Reach = .1 };
    // Spring
    foreach (var (name, build) in ((string, Func<Mesh>)[])[("a", BandedEgg), ("b", ZigzagEgg), ("c", DottedEgg)]) yield return new Model("occasions/egg_" + name, build()) { Grounded = false, Wash = .4 };
    yield return new Model("occasions/nest", Nest()) { Reach = .16 };
    yield return new Model("occasions/vase", Vase()) { Reach = .2 };
    yield return new Model("occasions/chick", Chick()) { Reach = .16 };
    yield return new Model("occasions/daisy", Daisy()) { Reach = .1, Wash = .7 };
  }

  private static V3 Around(double angle, double r, double y) => (Math.Sin(angle) * r, y, Math.Cos(angle) * r);

  /// <summary>A strip of cloth, or a shaving of wood: it follows a path drawn in X and Y, and is as wide as it is along Z.</summary>
  private static Mesh Ribbon(V3[] path, double width, double thick, Paint paint, double? endWidth = null) {
    var rings = new List<V3[]>();
    for (var i = 0; i < path.Length; i++) {
      var along = (path[Math.Min(i + 1, path.Length - 1)] - path[Math.Max(i - 1, 0)]).Unit;
      V3 up = new(-along.Y, along.X, 0), side = (0, 0, (width + (((endWidth ?? width) - width) * i / (path.Length - 1))) / 2);
      rings.Add([path[i] + (up * (thick / 2)) - side, path[i] + (up * (thick / 2)) + side, path[i] - (up * (thick / 2)) + side, path[i] - (up * (thick / 2)) - side]);
    }
    return Loft(rings, paint);
  }

  /// <summary>Two loops, two tails and a knot.</summary>
  private static Mesh Bow(double k, Paint paint) {
    var m = Mesh.Of(Block(.085, .070, .100, paint.Light, .018).Lift(.030));
    foreach (var s in (int[])[-1, 1]) {
      var loop = Ribbon(Curve(4, (.010, .020, 0), (.100, .110, 0), (.205, .125, 0), (.235, .060, 0), (.150, .012, 0), (.020, .016, 0)), .105, .016, paint).Turn(16);
      var tail = Ribbon(Curve(3, (.020, .010, 0), (.120, .012, 0), (.215, -.006, 0)), .070, .012, paint.Shade, .090).Turn(-34);
      foreach (var part in (Mesh[])[loop, tail]) m.Add(s > 0 ? part : part.Mirror());
    }
    return m.Scale(k);
  }

  // Winter ------------------------------------------------------------------------------------------------------

  private const int FOLDS = 10;

  /// <summary>One tier of the fir: wood cut in folds, with snow at the end of them.</summary>
  private static Mesh Skirt(double r, double h, double turn) {
    var m = new Mesh();
    var top = new V3(0, h, 0);
    for (var i = 0; i < FOLDS; i++) {
      double Angle(double at) => ((i + at) * Math.Tau / FOLDS) + turn;
      V3 ridge = Around(Angle(0), r, 0), valley = Around(Angle(.5), r * .74, h * .10), next = Around(Angle(1), r, 0), below = (0, h * .20, 0);
      foreach (var (a, b, paint) in ((V3, V3, Paint)[])[(ridge, valley, Jungle.Shade), (valley, next, Jungle)]) {
        // The snow stays where the branches end, never in a straight line.
        double sa = a == valley ? .95 : .85, sb = b == valley ? .95 : .85;
        V3 pa = V3.Lerp(top, a, sa), pb = V3.Lerp(top, b, sb);
        m.Polys.Add(new Poly([top, pa, pb], paint));
        m.Polys.Add(new Poly([pa, a, b, pb], paint == Jungle ? Snow.Light : Snow));
        m.Polys.Add(new Poly([below, b, a], Pine.Shade));
      }
    }
    return m;
  }

  private static Mesh Bauble(double r, Paint paint, bool striped) => Mesh.Of(
    striped
      ? Lathe(12, paint, 0, (0, -r), (r * .58, -r * .81), (r * .92, -r * .38, Cream), (r, 0, Cream), (r * .92, r * .38, paint), (r * .58, r * .81), (0, r))
      : Ball(r, paint, 12, 8).Repaint((c, _, p) => c.Y > r * .55 ? p.Light : p),
    Lathe(7, Gold, 0, (r * .32, r * .90), (r * .28, r * 1.16), (0, r * 1.20)));

  /// <summary>Carved in folds, in a painted tub, with everything on it: baubles, a string of beads, and on top a star that nobody has spent yet.</summary>
  /// <summary>The branches of the fir from the lowest: how wide, how high, where, and turned how much.</summary>
  private static readonly (double R, double H, double Y, double Turn)[] _branches = [(.690, .700, .500, 0), (.585, .610, .840, .31), (.470, .540, 1.150, .05), (.350, .470, 1.435, .36), (.225, .420, 1.690, .10)];

  private static Mesh Fir() {
    var m = Mesh.Of(
      Lathe(14, Crimson, .016, (.215, 0), (.285, .270)).Smooth(false), Lathe(14, Cream, .012, (.310, .262), (.318, .345)).Smooth(false), Lathe(14, Mud, 0, (.290, .330), (0, .350)),
      Lathe(9, Oak, 0, (.070, .320), (.050, .640)));
    // A row of diamonds around the tub.
    for (var i = 0; i < 14; i++) m.Add(Plate([(0, -.050), (.032, 0), (0, .050), (-.032, 0)], .014, Gold, .003).Tip(-14).Move(0, .140, .246).Turn((i + .5) * 360.0 / 14));
    Paint[] colors = [Crimson, Gold, Sky, Crimson, Cream, Gold, Magenta];
    var hung = 0;
    foreach (var (r, h, y, turn) in _branches) {
      m.Add(Skirt(r, h, turn).Lift(y));
      for (var i = 0; i < FOLDS; i++) {
        double angle = (i * Math.Tau / FOLDS) + turn, next = angle + (Math.Tau / FOLDS);
        // The beads go from fold to fold a little higher than the snow. There is a light on every fold: see below.
        V3 a = Around(angle, r * .66, y + (h * .34)), b = Around(next, r * .66, y + (h * .34));
        for (var k = 0; k < 3; k++) m.Add(Ball(.021, k == 0 ? Gold.Light : Gold, 6, 4).Move(V3.Lerp(a, b, k / 3.0) + new V3(0, k == 0 ? .012 : -.012, 0)));
        if ((i + hung) % 2 == 0) continue;
        var size = .050 + (.030 * r / .700);
        m.Add(Bauble(size, colors[(i + (hung * 3)) % colors.Length], (i / 2 + hung) % 3 == 0).Move(Around(angle, r * .965, y - size - .006)));
      }
      hung++;
    }
    return m.Add(Lathe(8, Brass, .004, (.040, 2.040), (.028, 2.186)), Plate(Star(5, .195, .090), .064, Gold, .020).Lift(2.260), Plate(Star(5, .104, .048), .084, Gold.Light, .010).Lift(2.260));
  }

  /// <summary>What shines on it when it's dark: a light on every fold, and the heart of the star.</summary>
  private static Mesh FirLights() {
    var m = Plate(Star(5, .108, .050), .090, GlowWindow, .010).Lift(2.260);
    foreach (var (r, h, y, turn) in _branches)
      for (var i = 0; i < FOLDS; i++) m.Add(Ball(.030, GlowWindow, 6, 4).Move(Around((i * Math.Tau / FOLDS) + turn, r * .675, y + (h * .34)) + new V3(0, .012, 0)));
    return m;
  }

  private const double SIDE = .56, TALL = .40, LID = .13;

  /// <summary>Two strips of cloth over a box, and down its sides.</summary>
  private static Mesh Strips(double w, double h, double d, double wide, Paint paint) =>
    Mesh.Of(Box(wide, h + .010, d + .020, paint, .004), Box(w + .020, h + .010, wide, paint, .004));

  /// <summary>A box without its lid, in the color that the game wants. There is something at the bottom of it, under some straw.</summary>
  private static Mesh Gift() {
    var m = new Mesh();
    const double WALL = .030;
    foreach (var turn in (int[])[0, 90, 180, 270]) m.Add(Box(SIDE, TALL, WALL, Tint, .008).Move(0, 0, (SIDE - WALL) / 2).Turn(turn), Box(.110, TALL + .002, .012, Gold, .003).Move(0, 0, (SIDE / 2) + .002).Turn(turn));
    m.Add(Box(SIDE - WALL, .030, SIDE - WALL, Tint.Shade, 0));
    var dice = new Dice(12);
    for (var i = 0; i < 26; i++) m.Add(Box(.018, .008, .22, i % 3 == 0 ? Straw.Light : Straw, 0).Tip(dice.Jitter(16)).Turn(dice.Range(0, 180)).Move(dice.Jitter(.12), .26 + dice.Range(0, .05), dice.Jitter(.12)));
    return m;
  }

  /// <summary>Its origin is where it lies on the box.</summary>
  private static Mesh GiftLid() => Mesh.Of(
    Box(SIDE + .044, LID, SIDE + .044, Tint, .014), Strips(SIDE + .044, LID, SIDE + .044, .110, Gold), Bow(1.05, Gold).Turn(45).Lift(LID + .006)).Lift(-LID * .62);

  /// <summary>Brown paper, red string and a twig: the ones that take longer to wrap than to buy.</summary>
  private static Mesh Parcel() {
    var m = Mesh.Of(Box(.82, .230, .54, Clay.Light, .016), Box(.030, .240, .552, Crimson, .004).Move(-.120, 0, 0), Box(.832, .240, .030, Crimson, .004), Bow(.62, Crimson).Turn(20).Move(-.120, .238, 0));
    for (var i = 0; i < 7; i++) foreach (var s in (int[])[-1, 1]) m.Add(Cone(.011, .115, i % 2 == 0 ? Pine : Jungle, 5).Tip(90).Turn(s * (52 - (i * 3))).Move(.050 + (i * .036), .248, s * .004));
    m.Add(Tube((.030, .246, 0), (.300, .250, 0), .009, Mud, 5));
    foreach (var (x, z) in ((double, double)[])[(.060, .030), (.038, -.024), (.080, -.008)]) m.Add(Ball(.024, Crimson, 8, 5).Move(x, .258, z));
    return m;
  }

  /// <summary>Two colors that go around a stick, however it bends: the wood itself is twisted, so that the stripes have clean edges.</summary>
  private static Mesh Twist(V3[] path, double r, Paint a, Paint b, int sides = 12, double turns = 5) {
    var rings = new List<V3[]>();
    var side = V3.Up.Cross((path[1] - path[0]).Unit) is { Length: > 1e-6 } across ? across.Unit : new V3(1, 0, 0);
    for (var i = 0; i < path.Length; i++) {
      var along = (path[Math.Min(i + 1, path.Length - 1)] - path[Math.Max(i - 1, 0)]).Unit;
      side = (side - (along * side.Dot(along))).Unit;
      var ring = new V3[sides];
      for (var k = 0; k < sides; k++) ring[k] = path[i] + (side * r).Rotate(along, (k * 360.0 / sides) + (i * 360.0 * turns / (path.Length - 1)));
      rings.Add(ring);
    }
    var m = Loft(rings, a, smooth: true);
    for (var i = 0; i < (path.Length - 1) * sides; i++) m.Polys[i].P = i % sides * 4 / sides % 2 == 0 ? a : b;
    return m;
  }

  private static V3[] Crook(double k) => [.. Curve(7, (0, 0, -.52), (0, 0, -.20), (0, 0, .12), (.012, 0, .30), (.090, 0, .425), (.205, 0, .435), (.290, 0, .345), (.300, 0, .220)).Select(p => p * k)];

  private static Mesh CandyCane() => Twist(Crook(1), .062, Crimson, Cream).Lift(.062);

  // Gingerbread --------------------------------------------------------------------------------------------------

  private static Mesh Icing(double r, params V3[] points) => Tube(Curve(4, points), [r], Cream.Light, 6);

  /// <summary>The figure that everybody has on this table, fresh from the oven: it lies on its back, its head towards -Z.</summary>
  private static Mesh Cookie() {
    var m = Slab([(-.150, .200), (-.060, .206), (0, .130), (.060, .206), (.150, .200), (.172, .160), (.112, .020), (.190, .006), (.216, -.034), (.190, -.076), (.082, -.086), (.090, -.170), (.046, -.222), (-.046, -.222), (-.090, -.170), (-.082, -.086), (-.190, -.076), (-.216, -.034), (-.190, .006), (-.112, .020), (-.172, .160)], .062, Terracotta.Shade, .016, top: Terracotta);
    const double Y = .064;
    foreach (var s in (int[])[-1, 1]) {
      m.Add(Icing(.009, (s * .072, Y, .176), (s * .098, Y, .158), (s * .118, Y, .180), (s * .148, Y, .162)), Icing(.009, (s * .158, Y, -.060), (s * .172, Y, -.040), (s * .156, Y, -.022), (s * .172, Y, -.004)));
      m.Add(Ball(.013, Ink, 8, 5).Move(s * .028, Y, -.172));
    }
    m.Add(Icing(.007, (-.036, Y, -.138), (0, Y, -.122), (.036, Y, -.138)));
    foreach (var (z, paint) in ((double, Paint)[])[(-.050, Crimson), (.004, Gold), (.058, Crimson)]) m.Add(Ball(.018, paint, 9, 5).Move(0, Y, z));
    return m;
  }

  private static Mesh StarCookie() {
    var m = Slab([.. Star(5, .200, .108).Select(p => (p.X, -p.Y))], .054, Terracotta.Shade, .014, top: Terracotta);
    for (var i = 0; i < 5; i++) m.Add(Icing(.009, Around(i * Math.Tau / 5, .035, .056), Around(i * Math.Tau / 5, .090, .056), Around(i * Math.Tau / 5, .142, .056)), Ball(.012, Gold, 7, 4).Move(Around((i + .5) * Math.Tau / 5, .062, .056)));
    return m;
  }

  /// <summary>Somebody couldn't wait.</summary>
  private static Mesh BittenCookie() {
    var rim = Enumerable.Range(0, 20).Select(i => i * Math.Tau / 20).Select(a => (X: Math.Sin(a) * .180, Z: Math.Cos(a) * .180)).Where(p => Math.Sqrt(((p.X - .150) * (p.X - .150)) + ((p.Z + .110) * (p.Z + .110))) > .095).ToList();
    // Three teeth.
    rim.InsertRange(rim.FindLastIndex(p => p.X > .100 && p.Z > -.080) + 1, [(.110, -.020), (.075, -.045), (.085, -.080), (.045, -.100), (.055, -.140)]);
    var m = Slab([.. rim.Select(p => (p.X, p.Z))], .054, Terracotta.Shade, .012, top: Terracotta);
    foreach (var (x, z, paint) in ((double, double, Paint)[])[(-.080, .060, Crimson), (.020, .100, Gold), (-.100, -.050, Gold), (-.010, .010, Crimson), (.095, .055, Sky), (-.040, -.110, Sky)]) m.Add(Ball(.017, paint, 8, 4).Move(x, .055, z));
    return m;
  }

  private static Mesh Gingerbread() {
    var m = Mesh.Of(Lathe(28, Cream, .008, (.300, 0), (.340, .016), (.500, .052), (.600, .086), (.590, .098), (.480, .070), (.350, .044), (0, .040))
      .Repaint((c, n, p) => n.Y > .5 && Math.Sqrt((c.X * c.X) + (c.Z * c.Z)) is > .50 and < .57 ? Crimson with { Step = p.Step } : p));
    m.Add(StarCookie().Turn(12).Move(-.230, .046, -.130), BittenCookie().Turn(24).Move(.225, .046, -.165), StarCookie().Scale(.94).Turn(40).Move(.140, .046, .230));
    m.Add(Cookie().Tip(13).Turn(8).Move(-.045, .118, .045));
    // Crumbs.
    foreach (var (x, z) in ((double, double)[])[(.360, -.020), (.400, -.090), (.330, .040), (.300, -.350)]) m.Add(Rock(.016, .012, .014, 8, (int)((x + z) * 900), Terracotta, 0).Move(x, .058, z));
    return m;
  }

  // The mug -----------------------------------------------------------------------------------------------------

  /// <summary>The usual mug in its winter clothes: knitted by somebody's aunt, with cocoa, three marshmallows and a cane to stir them.</summary>
  private static Mesh WinterMug() {
    var m = Table.Mug();
    m.Add(Lathe(24, Crimson, .010, (.336, .120), (.352, .128), (.354, .440), (.338, .450)), Lathe(24, Cream, .008, (.356, .118), (.358, .158)), Lathe(24, Cream, .008, (.356, .410), (.358, .4520)));
    // Two rows of little firs between the hems, as on every sweater of that aunt. The handle comes out between them.
    const int STITCHES = 18;
    for (var i = 0; i < STITCHES; i++) {
      var turn = (i + .5) * 360.0 / STITCHES;
      m.Add(Plate([(-.026, 0), (.026, 0), (.012, .026), (.020, .026), (0, .064), (-.020, .026), (-.012, .026)], .012, Cream, .002).Move(0, .226, .353).Turn(turn));
      m.Add(Plate([(0, -.012), (.012, 0), (0, .012), (-.012, 0)], .012, Gold, .001).Move(0, .330, .353).Turn(turn), Plate([(0, -.010), (.010, 0), (0, .010), (-.010, 0)], .012, Cream, .001).Move(0, .198, .353).Turn(turn + 10));
      m.Add(Plate([(0, -.012), (.012, 0), (0, .012), (-.012, 0)], .012, Cream, .001).Move(0, .366, .353).Turn(turn + 10));
    }
    foreach (var (x, z, turn, tilt) in ((double, double, double, double)[])[(-.110, .060, 20, 6), (.030, .130, 55, -8), (-.020, -.060, 80, 10)]) m.Add(Block(.105, .080, .105, Snow, .026).Roll(tilt).Turn(turn).Move(x, .545, z));
    // The cane leans on the rim, its hook outside.
    return m.Add(Twist(Crook(.86), .040, Crimson, Cream).Tip(-90).Roll(-20).Turn(38).Move(.120, .500, -.060));
  }

  /// <summary>For the corners of the tray.</summary>
  private static Mesh Holly() {
    static Mesh Leaf(Paint paint) => Plate([(0, 0), (.038, .024), (.034, .056), (.066, .084), (.044, .112), (.058, .150), (.024, .160), (0, .205), (-.024, .160), (-.058, .150), (-.044, .112), (-.066, .084), (-.034, .056), (-.038, .024)], .014, paint, .005).Bend(150).Tip(74);
    var m = Mesh.Of(Leaf(Jungle).Turn(20), Leaf(Pine).Turn(140), Leaf(Jungle.Light).Turn(262));
    foreach (var (x, y, z) in ((double, double, double)[])[(.022, .046, .020), (-.026, .044, .010), (.004, .044, -.030)]) m.Add(Ball(.029, Crimson, 10, 6).Move(x, y, z), Ball(.007, Ink, 5, 3).Move(x, y + .028, z));
    return m.Scale(1.25);
  }

  // New Year ----------------------------------------------------------------------------------------------------

  /// <summary>Where the hands turn, in front of the face.</summary>
  private static readonly V3 _axis = (0, .500, .148);

  /// <summary>An alarm clock with two bells. Its hands are put on by the game, because it tells the right time.</summary>
  private static Mesh Clock() {
    var m = Mesh.Of(
      Lathe(28, Teal, .020, (.330, -.110), (.360, -.080), (.360, .080), (.340, .110)).Tip(90).Lift(_axis.Y), Lathe(28, Cream, 0, (.330, .100), (.330, .117), (.285, .118), (.230, .118), (.120, .118), (0, .118)).Tip(90).Lift(_axis.Y),
      Torus(.340, .026, Brass, 28, 8).Tip(90).Move(0, _axis.Y, .116));
    for (var i = 0; i < 12; i++) {
      var quarter = i % 3 == 0;
      m.Add(Block(quarter ? .026 : .014, quarter ? .064 : .036, .012, quarter ? Ink : Walnut, .003).Lift(.268).Roll(i * 30).Move(0, _axis.Y, .122));
    }
    foreach (var s in (int[])[-1, 1]) {
      m.Add(Lathe(10, Brass, .006, (.030, 0), (.044, .030), (.030, .200)).Roll(s * 26).Move(s * .240, .0115, 0));
      m.Add(Mesh.Of(Dome(.150, Brass, 16, 5, .82), Ball(.026, Gold, 8, 5).Lift(.136), Peg(.016, .070, Iron, 0, 7).Lift(-.060)).Roll(s * -30).Move(s * .205, .800, 0));
    }
    // The hammer between the bells, and the handle over them.
    return m.Add(Peg(.014, .130, Iron, 0, 7).Lift(.840), Ball(.034, Iron, 9, 6).Lift(.985), Tube(Curve(6, (-.166, .912, 0), (-.112, 1.090, 0), (0, 1.140, 0), (.112, 1.090, 0), (.166, .912, 0)), [.020], Brass, 8), Lathe(8, Brass, .004, (.040, -.130), (.040, -.100)).Tip(90).Lift(_axis.Y));
  }

  /// <summary>It points up at twelve, one long: the game makes a long one and a short one of it.</summary>
  private static Mesh ClockHand() => Mesh.Of(Plate([(-.050, -.16), (.050, -.16), (.075, .52), (0, 1), (-.075, .52)], .030, Ink, .004), Lathe(10, Gold, 0, (.110, -.020), (.110, .024), (0, .034)).Tip(90));

  private static Mesh Goblet() {
    var m = Mesh.Of(
      Lathe(20, Paints.Ice, .006, (.165, 0), (.160, .016), (.040, .044), (.026, .080), (.026, .260), (.050, .310), (.150, .380), (.196, .470), (.206, .580), (.192, .584), (.180, .500)),
      Lathe(20, Gold, 0, (.186, .520), (0, .524)).Repaint((c, _, p) => Math.Sqrt((c.X * c.X) + (c.Z * c.Z)) > .12 ? Gold.Light : Straw.Light), Lathe(12, Brass, .004, (.040, .262), (.040, .284)));
    var dice = new Dice(3);
    for (var i = 0; i < 9; i++) m.Add(Ball(dice.Range(.009, .017), Cream.Light, 7, 4).Move(dice.Jitter(.11), .528, dice.Jitter(.11)));
    return m;
  }

  /// <summary>For the head of a meeple.</summary>
  private static Mesh PartyHat() {
    var m = Twist([(0, 0, 0), (0, .035, 0), (0, .070, 0), (0, .105, 0), (0, .140, 0), (0, .175, 0), (0, .210, 0), (0, .236, 0)], .100, Tint, Cream, 16, .9);
    m.Map(p => new V3(p.X * (1 - (p.Y / .250)), p.Y, p.Z * (1 - (p.Y / .250))));
    return m.Add(Rock(.040, .040, .040, 18, 3, Gold, .004, .10).Lift(.244), Torus(.100, .010, Gold, 16, 5).Lift(.006));
  }

  /// <summary>A strip of colored paper that has been thrown and has stopped where it liked.</summary>
  private static Mesh Streamer() {
    var rings = new List<V3[]>();
    const int STEPS = 76;
    for (var i = 0; i <= STEPS; i++) {
      double t = (double)i / STEPS, a = t * Math.Tau * 4.2, r = .085 + (.075 * Math.Sin(t * Math.PI));
      V3 way = new(Math.Sin(a), -Math.Cos(a), 0), middle = new((way.X * r) + (Math.Sin(t * 3) * .10), (way.Y * r) + r + .006, (t - .5) * 1.10);
      V3 side = (0, 0, .040);
      rings.Add([middle + (way * .005) - side, middle + (way * .005) + side, middle - (way * .005) + side, middle - (way * .005) - side]);
    }
    var m = Loft(rings, Tint);
    for (var i = 0; i < STEPS * 4; i++) m.Polys[i].P = i % 4 == 2 ? Tint.Light : Tint;
    return m;
  }

  /// <summary>What is left of the confetti, all around.</summary>
  private static Mesh Scraps() {
    var (m, dice) = (new Mesh(), new Dice(31));
    Paint[] colors = [Crimson, Gold, Sky, Moss, Magenta, Cream, Pumpkin];
    for (var i = 0; i < 46; i++) {
      double a = dice.Range(0, Math.Tau), r = Math.Sqrt(dice.Next()) * 1.15;
      var paint = colors[i % colors.Length];
      var bit = (i % 3) switch { 0 => Box(.052, .008, .052, paint, 0), 1 => Lathe(7, paint, 0, (.030, 0), (.030, .008)).Smooth(false), _ => Box(.090, .008, .026, paint, 0) };
      m.Add(bit.Tip(dice.Jitter(7)).Turn(dice.Range(0, 360)).Move(Math.Sin(a) * r, .004, Math.Cos(a) * r * .8));
    }
    return m;
  }

  // Halloween ---------------------------------------------------------------------------------------------------

  private const double PUMPKIN_R = .54, PUMPKIN_H = .80;
  private const int RIBS = 10;

  /// <summary>How far the skin of the pumpkin is from its middle, at an angle and at a height.</summary>
  private static double Skin(double angle, double y) {
    var u = (y / PUMPKIN_H * 2) - 1;
    var belly = Math.Pow(Math.Max(0, 1 - Math.Pow(Math.Abs(u), 2.4)), .5);
    return PUMPKIN_R * belly * (1 - (.085 * Math.Pow(Math.Abs(Math.Cos(angle * RIBS / 2)), 5)));
  }

  private static Mesh PumpkinBody() {
    const int SIDES = RIBS * 6, RINGS = 14;
    var m = new Mesh();
    V3 At(int i, int j) {
      double angle = i * Math.Tau / SIDES, y = PUMPKIN_H * (1 - Math.Cos(Math.PI * j / RINGS)) / 2, r = Skin(angle, y);
      // The top is a little hollow, where the stem is.
      return Around(angle, r, j == RINGS ? y - .05 : j == RINGS - 1 ? y - .012 : y);
    }
    for (var i = 0; i < SIDES; i++) {
      // The grooves are the sides that are the closest to the middle.
      var paint = (i % 6) switch { 0 or 5 => Pumpkin.Shade, 2 or 3 => Pumpkin.Light, _ => Pumpkin };
      for (var j = 0; j < RINGS; j++) {
        V3 a = At(i, j), b = At(i + 1, j), c = At(i + 1, j + 1), d = At(i, j + 1);
        m.Polys.Add(new Poly(j == 0 ? [a, c, d] : j == RINGS - 1 ? [a, b, d] : [a, b, c, d], paint, smooth: true));
      }
    }
    m.Outward();
    m.Add(Lathe(7, Moss, .010, (.095, 0), (.060, .060), (.048, .150)).Smooth(false).Roll(-12).Move(0, .735, 0), Lathe(7, Olive, 0, (.050, 0), (0, .012)).Smooth(false).Roll(-12).Move(.030, .880, 0));
    m.Add(Tube(Curve(5, (.060, .790, .030), (.190, .850, .100), (.300, .800, .060), (.360, .850, .130), (.420, .790, .110)), [.013, .012, .011, .010, .009, .008, .006], Moss, 6));
    // What is left around the cuts is lighter than the skin, and behind it is dark.
    m.Add(Carved(1.16, .010, Straw), Carved(1.0, .015, Walnut.Shade));
    return Leaning(m);
  }

  /// <summary>The fire that can be seen through the cuts; the game takes it away when it goes out.</summary>
  private static Mesh PumpkinLight() => Leaning(Carved(.96, .021, GlowFire).Repaint((c, _, p) => c.Y < .42 ? GlowWindow : p));

  /// <summary>It leans back a little, or who sits at the table would only see its forehead.</summary>
  private static Mesh Leaning(Mesh pumpkin) => pumpkin.Tip(-13).Move(0, .012, .060);

  /// <summary>Two eyes, a nose and a crooked smile, on the skin of the pumpkin.</summary>
  private static Mesh Carved(double k, double rise, Paint paint) {
    var m = new Mesh();
    void Cut((double X, double Y) at, params (double X, double Y)[] outline) {
      var grown = outline.Select(p => ((p.X * k) + at.X, (p.Y * k) + at.Y)).ToArray();
      // It reaches into the pumpkin, or one could look under it.
      m.Add(Slab([.. grown.Select(p => (p.Item1, -p.Item2))], rise + .012, paint, 0).Tip(90).Refine(.055));
    }
    Cut((-.190, .590), (-.100, -.060), (.105, -.045), (.030, .105));
    Cut((.190, .590), (-.105, -.045), (.100, -.060), (-.030, .105));
    Cut((0, .490), (-.036, -.026), (.036, -.026), (0, .046));
    Cut((0, .335), (-.300, .085), (-.215, .040), (-.175, .078), (-.125, .012), (-.060, .000), (-.050, .048), (.028, .044), (.036, -.004), (.120, .010), (.150, .062), (.205, .036), (.300, .085),
      (.225, -.058), (.120, -.108), (.090, -.062), (.010, -.070), (-.004, -.126), (-.120, -.108), (-.225, -.058));
    return m.Map(p => {
      var angle = p.X / PUMPKIN_R;
      return Around(angle, Skin(angle, Math.Clamp(p.Y, .02, PUMPKIN_H - .02)) + p.Z - .006, p.Y);
    });
  }

  private static Mesh Gourd() {
    static Mesh One(Paint skin, Paint stripe, double k) => Mesh.Of(
      Lathe(16, skin, 0, (0, 0), (.110, .002), (.176, .066), (.186, .130), (.150, .205), (.090, .270), (.066, .330), (.062, .372), (.030, .396), (0, .398)).Repaint((c, _, p) => (int)Math.Floor((Math.Atan2(c.X, c.Z) / Math.Tau * 16) + 16) % 4 == 0 ? stripe : p),
      Tube(Curve(3, (0, .390, 0), (.012, .440, 0), (.050, .476, 0)), [.020, .017, .014, .013], Olive, 6)).Scale(k);
    return Mesh.Of(One(Moss, Straw, 1), One(Mustard, Pumpkin, .84).Tip(84).Turn(-40).Move(.330, .150, -.060), One(Straw.Light, Moss, .70).Turn(60).Move(.150, 0, .300));
  }

  /// <summary>Its tip has seen better times. It fits the head of a meeple, and larger it keeps the coffee warm.</summary>
  private static Mesh WitchHat() => Mesh.Of(
    Lathe(16, Plum, .006, (.120, 0), (.160, .004), (.156, .016), (.090, .020)).Map(p => p with { Y = p.Y + (.020 * Math.Sin(Math.Atan2(p.X, p.Z) * 2) * Math.Sqrt((p.X * p.X) + (p.Z * p.Z)) / .16) }),
    Tube(Curve(4, (0, .006, 0), (0, .090, 0), (.020, .165, 0), (.075, .215, 0), (.120, .195, 0)), [.092, .088, .082, .076, .069, .062, .054, .046, .038, .031, .024, .018, .012, .008, .004, .001], Plum, 14),
    Lathe(16, GlowLava, 0, (.094, .018), (.089, .048)).Repaint(Pumpkin), Block(.046, .042, .012, Gold, .004).Move(0, .034, .092), Block(.022, .018, .014, Plum, .002).Move(0, .034, .094));

  private static Mesh Sweet() {
    var m = Ball(.074, Tint, 12, 8).Scale(1.12, .92, 1).Repaint((c, _, p) => (int)Math.Floor((Math.Atan2(c.Y, c.Z) / Math.Tau * 12) + 12) % 3 == 0 ? Cream : p);
    foreach (var s in (int[])[-1, 1]) for (var i = 0; i < 5; i++) m.Add(Hull(i % 2 == 0 ? Tint : Tint.Light, 0, (s * .066, 0, 0), (s * .150, .046, .008), (s * .150, .046, -.008), (s * .158, -.006, .012), (s * .158, -.006, -.012)).Map(p => p.Rotate((1, 0, 0), i * 72)));
    return m.Lift(.066);
  }

  private static Mesh Spider() {
    var m = Mesh.Of(Ball(.062, Ink, 12, 8).Scale(1, .84, 1.15).Move(0, .074, -.050), Ball(.040, Ink, 10, 7).Move(0, .066, .046), Plate([(0, .028), (.014, .012), (.006, 0), (.014, -.012), (0, -.028), (-.014, -.012), (-.006, 0), (-.014, .012)], .008, Pumpkin, .001).Tip(-78).Move(0, .127, -.050));
    foreach (var s in (int[])[-1, 1]) {
      m.Add(Ball(.009, Gold, 6, 4).Move(s * .015, .080, .080));
      for (var i = 0; i < 4; i++) {
        var (sin, cos) = Math.SinCos((-52 + (i * 34)) * Math.PI / 180);
        m.Add(Tube(Curve(3, (s * .030, .064, .010 + (i * -.012)), (s * (.050 + (cos * .070)), .150, sin * -.090), (s * (.050 + (cos * .130)), .050, sin * -.160), (s * (.050 + (cos * .150)), 0, sin * -.180)), [.011, .010, .009, .008, .007, .006, .005], Ink, 5));
      }
    }
    return m;
  }

  // Spring ------------------------------------------------------------------------------------------------------

  private const double EGG_H = .225, EGG_R = .165;
  /// <summary>How thick an egg is, from -1 at the big end to 1 at the small one.</summary>
  private static double Shell(double u) => EGG_R * Math.Sqrt(Math.Max(0, 1 - (u * u))) * (1 - (.17 * u));

  /// <summary>An egg with its middle at the origin and the small end up, painted in rings.</summary>
  private static Mesh Egg(Func<double, Paint> paint) {
    const int RINGS = 24;
    return Lathe(20, Tint, 0, [.. Enumerable.Range(0, RINGS + 1).Select(i => {
      var u = -Math.Cos(Math.PI * i / RINGS);
      return new Ring(i is 0 or RINGS ? 0 : Shell(u), u * EGG_H, paint((u - Math.Cos(Math.PI * (i + 1) / RINGS)) / 2));
    })]);
  }

  /// <summary>Paints a shape on the shell, one after the other all around.</summary>
  private static Mesh Row(int count, double y, Paint paint, params (double X, double Y)[] shape) {
    var m = new Mesh();
    for (var i = 0; i < count; i++) m.Add(Slab([.. shape.Select(p => (p.X, -p.Y))], .006, paint, 0).Tip(90).Refine(.050).Map(p => Around((p.X / EGG_R) + ((i + .5) * Math.Tau / count), Shell(Math.Clamp((p.Y + y) / EGG_H, -.99, .99)) + p.Z, p.Y + y)));
    return m;
  }

  private static Mesh BandedEgg() => Egg(u => Math.Abs(u) < .22 ? Cream : Math.Abs(u) is > .34 and < .48 ? Gold : Math.Abs(u) is > .66 and < .80 ? Cream : Tint)
    .Add(Row(10, 0, Crimson, (0, -.032), (.026, 0), (0, .032), (-.026, 0)));

  private static Mesh ZigzagEgg() => Egg(u => u is > -.10 and < .02 ? Tint.Light : Tint)
    .Add(Row(9, .078, Cream, (-.050, -.026), (0, .024), (.050, -.026), (.050, .004), (0, .054), (-.050, .004)), Row(9, -.078, Cream, (-.058, .026), (0, -.024), (.058, .026), (.058, -.004), (0, -.054), (-.058, -.004)), Row(9, -.008, Gold, [.. Circle(.015, 7)]));

  private static Mesh DottedEgg() => Egg(u => u > .62 ? Tint.Light : Tint)
    .Add(Row(7, .100, Cream, [.. Circle(.021, 8)]), Row(9, .030, Gold, [.. Circle(.017, 8)]), Row(8, -.050, Cream, [.. Circle(.026, 8)]), Row(8, -.120, Crimson, [.. Circle(.018, 8)]));

  private static Mesh Nest() {
    var (m, dice) = (Mesh.Of(Torus(.262, .072, Mud, 20, 8).Lift(.070), Lathe(16, Mud.Shade, 0, (.250, .010), (.250, .030), (0, .020))), new Dice(9));
    for (var i = 0; i < 150; i++) {
      // Twigs all around the ring, on the outside of it, over it and a little inside.
      double a = i * 137.5, b = dice.Range(-.5, 2.6), r = .262 + (Math.Cos(b) * .076);
      m.Add(Box(.018, .014, dice.Range(.16, .28), (i % 5) switch { 0 => Straw, 1 => Mud.Light, 2 => Clay, 3 => Oak, _ => Mud }, 0).Tip(dice.Jitter(13)).Turn(90 + dice.Jitter(20)).Move(0, .070 + (Math.Sin(b) * .076), r).Turn(a));
    }
    foreach (var (x, z, turn, tilt) in ((double, double, double, double)[])[(-.085, .030, 20, 62), (.085, .050, 130, 58), (.010, -.090, 250, 66)]) {
      var egg = Egg(_ => Paints.Ice).Scale(.62);
      for (var i = 0; i < 9; i++) egg.Add(Ball(.008, Slate, 5, 3).Move(Around(i * 2.4, Shell(-.5 + (i * .12)) * .62, (-.5 + (i * .12)) * EGG_H * .62)));
      m.Add(egg.Tip(tilt).Turn(turn).Move(x, .120, z));
    }
    return m;
  }

  private static Mesh Vase() {
    var m = Mesh.Of(Lathe(20, Cream, .008, (.130, 0), (.150, .020), (.215, .150), (.222, .240), (.170, .370), (.110, .440), (.112, .480), (.146, .530), (.130, .532), (.096, .470)), Lathe(20, Sea, 0, (.219, .180), (.225, .216), (.220, .256)), Lathe(20, Sea, 0, (.127, .430), (.114, .446)));
    for (var i = 0; i < 10; i++) m.Add(Plate([(0, -.030), (.020, 0), (0, .030), (-.020, 0)], .012, Gold, .002).Move(0, .216, .222).Turn(i * 36), Plate([(0, -.022), (.014, 0), (0, .022), (-.014, 0)], .012, Sea, .002).Tip(28).Move(0, .118, .198).Turn((i * 36) + 18));
    static V3 Reach(double turn, double lean, double h) => Around(turn * Math.PI / 180, lean, h);
    static Mesh Tulip(Paint paint) {
      var cup = new Mesh();
      for (var i = 0; i < 6; i++) cup.Add(Hull(i % 2 == 0 ? paint : paint.Light, .004, (-.030, .010, .020), (.030, .010, .020), (-.044, .080, .052), (.044, .080, .052), (0, .168, .034), (0, .070, .072), (0, 0, 0)).Scale(i % 2 == 0 ? 1 : .955, 1, i % 2 == 0 ? 1 : .955).Turn(i * 60));
      return cup;
    }
    static Mesh Bloom() {
      var bloom = Mesh.Of(Ball(.036, Gold, 10, 6).Scale(1, .6, 1).Lift(.016));
      for (var i = 0; i < 9; i++) bloom.Add(Plate([(-.014, .026), (.014, .026), (.026, .092), (0, .118), (-.026, .092)], .012, Cream.Light, .003).Tip(80).Turn(i * 40));
      return bloom;
    }
    foreach (var (turn, lean, h, head, tip) in ((double, double, double, Mesh, double)[])[
      (20, .150, 1.020, Tulip(Crimson), 12), (150, .170, .930, Tulip(Mustard), 16), (265, .160, .985, Tulip(Violet), 14), (85, .250, .840, Bloom(), 34), (212, .260, .810, Bloom(), 38), (330, .255, .860, Bloom(), 34),
    ]) {
      var at = Reach(turn, lean, h);
      m.Add(Tube(Curve(5, (0, .460, 0), Reach(turn, lean * .35, h * .74), at), [.012], Leaf, 6), head.Tip(tip).Turn(turn).Move(at));
    }
    for (var i = 0; i < 6; i++) m.Add(Parts.Frond(.34 + (i % 2 * .07), .085, i % 2 == 0 ? Leaf : Moss, 190, .012).Tip(16 + (i % 3 * 9)).Turn((i * 60) + 48).Lift(.480));
    return m.Wind(p => Math.Clamp((p.Y - .52) * .9, 0, .55));
  }

  private static Mesh Chick() {
    var m = Mesh.Of(
      Ball(.180, Mustard, 16, 10).Scale(1, .94, 1.10).Lift(.205), Ball(.130, Gold, 14, 9).Move(0, .425, .060), Hull(Pumpkin, .005, (-.030, .420, .180), (.030, .420, .180), (0, .446, .180), (0, .396, .184), (0, .416, .252)),
      Hull(Mustard, .006, (-.050, .230, -.160), (.050, .230, -.160), (0, .180, -.180), (0, .330, -.270), (0, .280, -.150)));
    foreach (var s in (int[])[-1, 1]) {
      m.Add(Ball(.019, Ink, 9, 6).Move(s * .058, .452, .166), Ball(.006, Snow, 5, 3).Move((s * .058) - .004, .460, .184), Ball(.024, Blossom, 8, 5).Scale(1, .7, .4).Move(s * .088, .410, .154));
      m.Add(Ball(.100, Gold, 12, 7).Scale(.42, .82, 1.15).Tip(16).Turn(s * -8).Move(s * .158, .222, -.018));
      foreach (var a in (int[])[-26, 0, 26]) m.Add(Box(.020, .016, .078, Pumpkin, .004).Move(0, 0, .040).Turn(a).Move(s * .070, 0, .020));
      m.Add(Peg(.012, .066, Pumpkin, 0, 6).Move(s * .070, .004, .030));
    }
    foreach (var a in (int[])[-24, 0, 24]) m.Add(Cone(.016, .070, Gold, 6).Roll(a).Move(0, .545, .050));
    return m;
  }

  private static Mesh Daisy() {
    var m = Mesh.Of(Ball(.042, Gold, 12, 7).Scale(1, .62, 1).Lift(.058), Lathe(8, Leaf, 0, (.016, .002), (.026, .042)));
    for (var i = 0; i < 10; i++) m.Add(Plate([(-.015, .030), (.015, .030), (.028, .104), (0, .136), (-.028, .104)], .013, i % 2 == 0 ? Cream.Light : Snow, .004).Tip(84 + (i % 2 * 6)).Turn(i * 36).Lift(.042));
    foreach (var a in (int[])[30, 160, 285]) m.Add(Plate([(0, 0), (.040, .060), (.030, .130), (0, .180), (-.030, .130), (-.040, .060)], .012, a == 160 ? Moss : Leaf, .004).Bend(120).Tip(80).Turn(a).Lift(.004));
    return m;
  }
}
