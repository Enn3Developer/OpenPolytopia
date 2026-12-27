using ModelForge.Kit;
using static ModelForge.Kit.Paints;
using static ModelForge.Kit.Shapes;
using static ModelForge.Models.Parts;

namespace ModelForge.Models;

/// <summary>
/// Chunky little things the interface uses in place of flat icons. They look towards +Z, have a clear outline and
/// few big shapes, because most of the time they are seen a couple of dozen pixels tall.
/// </summary>
public static class Tokens {
  public static IEnumerable<Model> All() {
    foreach (var (name, build) in ((string, Func<Mesh>)[])[
      ("star", Star), ("coin", Coin), ("coin_blank", BlankCoin), ("heart", Heart), ("sword", Sword), ("shield", Shield), ("boot", Boot), ("bow", Bow), ("meeple", Meeple), ("crown", Crown),
      ("book", Book), ("map", Map), ("chronicle", Chronicle), ("bubble", Bubble), ("spyglass", Spyglass), ("bell", Bell), ("flag", Flag), ("door", Door),
      ("hourglass", Hourglass), ("trophy", Trophy), ("lock", Lock), ("robot", Robot), ("camera", Camera), ("sapling", Sapling), ("torch", Torch), ("hammer", Hammer), ("ice", Ice), ("bomb", Bomb),
      ("campfire", Campfire), ("medal", Medal), ("potion", Potion), ("horn", Horn), ("magnifier", Magnifier), ("starfish", Starfish), ("axe", Axe), ("snowflake", Snowflake), ("bucket", Bucket), ("sponge", Sponge), ("watering_can", WateringCan), ("leftovers", Leftovers),
      ("note", Note), ("gear", Gear), ("anchor", Anchor), ("stool", Stool), ("signpost", Signpost),
      ("cat", Cat), ("bear", Bear), ("rabbit", Rabbit), ("duck", Duck), ("whale", Whale), ("turtle", Turtle), ("elephant", Elephant), ("fox", Fox),
    ]) yield return new Model("tokens/" + name, build()) { Grounded = false, Wash = .35 };
  }

  private static Mesh Disc(double r, double h, Paint paint, double bevel = .010, int sides = 14) => Lathe(sides, paint, bevel, (r, 0), (r, h)).Smooth(false).Tip(90);

  /// <summary>Coin with a raised rim, cut with a few strokes of the knife instead of turned. There is room for a price on it.</summary>
  private static Mesh BlankCoin() => Mesh.Of(Disc(.200, .060, Brass, .014), Lathe(14, Gold, .006, (.166, 0), (.166, .010)).Smooth(false).Tip(90).Move(0, 0, .058));

  /// <summary>Money, wherever it stands next to a number: the same coin as the ones on the table.</summary>
  private static Mesh Coin() => BlankCoin().Add(Plate(Shapes.Star(5, .142, .068), .050, Gold.Light, .016).Move(0, -.006, .078));

  /// <summary>A star alone has nothing to do with money: somebody has deserved it.</summary>
  private static Mesh Star() => Mesh.Of(Plate(Shapes.Star(5, .225, .112), .080, Brass, .022), Plate(Shapes.Star(5, .160, .078), .050, Gold.Light, .016).Move(0, 0, .044));

  private static Mesh Heart() => Plate([(0, -.170), (.100, -.075), (.170, .010), (.186, .080), (.150, .142), (.085, .156), (.030, .126), (0, .086), (-.030, .126), (-.085, .156), (-.150, .142), (-.186, .080), (-.170, .010), (-.100, -.075)], .120, Crimson, .036);

  private static Mesh Sword() => Mesh.Of(
    Hull(Steel.Light, .004, (0, .420, 0), (.052, .340, 0), (.056, .020, 0), (-.052, .340, 0), (-.056, .020, 0), (0, .330, .034), (0, .020, .036), (0, .330, -.034), (0, .020, -.036)).Repaint((_, n, p) => n.X > .1 ? Steel : p),
    Hull(Brass, .012, (-.150, .020, -.032), (.150, .020, -.032), (-.150, .020, .032), (.150, .020, .032), (-.130, -.036, -.032), (.130, -.036, -.032), (-.130, -.036, .032), (.130, -.036, .032)),
    Shapes.Block(.054, .120, .050, Walnut, .012).Lift(-.092), Shapes.Block(.086, .066, .070, Gold, .020).Lift(-.176)).Roll(-42);

  private static Mesh Shield() {
    (double, double)[] shape(double k) => [(0, -.215 * k), (.105 * k, -.130 * k), (.165 * k, -.010 * k), (.172 * k, .160 * k), (.090 * k, .150 * k), (0, .180 * k), (-.090 * k, .150 * k), (-.172 * k, .160 * k), (-.165 * k, -.010 * k), (-.105 * k, -.130 * k)];
    return Mesh.Of(Plate(shape(1), .070, Brass, .014), Plate(shape(.82), .040, Tint, .010).Move(0, 0, .034), Plate(Shapes.Star(4, .085, .034), .030, Cream, .008).Move(0, .010, .056));
  }

  private static Mesh Boot() => Mesh.Of(
    Plate([(-.120, -.150), (.190, -.150), (.198, -.090), (.150, -.040), (.060, -.010), (.050, .110), (-.112, .110)], .150, Clay, .026),
    Plate([(-.132, -.196), (.206, -.196), (.206, -.146), (-.132, -.146)], .170, Ink, .012), Plate([(-.128, .090), (.066, .090), (.072, .172), (-.134, .172)], .178, Cream, .018),
    Shapes.Block(.179, .026, .160, Walnut, .006).Move(-.031, .020, 0));

  private static Mesh Bow() {
    var arc = Curve(5, (-.020, -.240, 0), (.105, -.140, 0), (.140, 0, 0), (.105, .140, 0), (-.020, .240, 0));
    return Mesh.Of(Tube(arc, [.014, .018, .022, .026, .028, .030, .031, .032, .032, .033, .034, .033, .032, .032, .031, .030, .028, .026, .022, .018, .014], Oak, 6, false),
      Shapes.Block(.012, .470, .012, Cream, 0).Move(-.020, 0, 0), Tube((-.110, 0, .030), (.215, 0, .030), .013, Birch, 5), Hull(Steel, .003, (.300, 0, .030), (.195, .044, .030), (.195, -.044, .030), (.205, 0, .060), (.205, 0, 0)),
      Plate([(-.150, .042), (-.070, .042), (-.050, 0), (-.070, -.042), (-.150, -.042), (-.125, 0)], .018, Crimson, .004).Move(0, 0, .030)).Roll(28);
  }

  private static Mesh Meeple() => Plate([(-.160, -.180), (-.050, -.180), (0, -.100), (.050, -.180), (.160, -.180), (.112, -.030), (.196, -.010), (.190, .050), (.080, .066), (.086, .150), (.044, .192), (-.044, .192), (-.086, .150), (-.080, .066), (-.190, .050), (-.196, -.010), (-.112, -.030)], .120, Tint, .026);

  // The other pieces of a player: animals sawn out of the same plank as the meeple, looking to the left.

  private static Mesh Animal(params (double, double)[] outline) => Plate(outline, .120, Tint, .020);

  /// <summary>A layer glued on both sides of an animal, a little darker or lighter than the rest.</summary>
  private static Mesh Layer((double, double)[] outline, Paint paint) => Plate(outline, .164, paint, .016);

  private static Mesh Cat() => Animal(
    (-.140, -.200), (-.136, -.156), (-.092, -.140), (-.098, -.030), (-.140, .014), (-.186, .040), (-.194, .092), (-.158, .134), (-.150, .222), (-.100, .172), (-.060, .172), (-.022, .216), (-.016, .110), (.010, .054),
    (.074, .000), (.110, -.076), (.120, -.138), (.150, -.130), (.158, -.050), (.136, .040), (.176, .078), (.222, .000), (.226, -.110), (.196, -.176), (.150, -.200));

  private static Mesh Bear() => Animal(
    (-.236, -.010), (-.232, .046), (-.186, .076), (-.176, .126), (-.136, .140), (-.108, .104), (-.030, .144), (.080, .140), (.176, .100), (.222, .020), (.220, -.186), (.112, -.186), (.098, -.092), (-.008, -.092),
    (-.022, -.186), (-.130, -.186), (-.142, -.072), (-.190, -.052));

  private static Mesh Rabbit() => Animal(
    (-.166, -.200), (-.160, -.156), (-.104, -.146), (-.122, -.064), (-.176, -.030), (-.200, .020), (-.164, .076), (-.124, .092), (-.136, .206), (-.104, .240), (-.066, .206), (-.056, .104), (-.004, .200), (.040, .208), (.044, .164),
    (-.006, .054), (.090, .020), (.162, -.040), (.188, -.106), (.228, -.092), (.240, -.140), (.200, -.176), (.180, -.200));

  private static Mesh Duck() => Animal(
    (-.236, .070), (-.230, .104), (-.158, .124), (-.130, .178), (-.076, .204), (-.018, .182), (.010, .120), (-.004, .050), (.076, .014), (.150, .034), (.226, .104), (.228, .010), (.184, -.110), (.104, -.176),
    (-.090, -.176), (-.170, -.112), (-.176, -.030), (-.132, .034), (-.160, .062))
    .Add(Layer([(-.050, -.010), (.060, -.040), (.150, -.020), (.112, -.090), (.020, -.116), (-.050, -.080)], Tint.Shade));

  private static Mesh Whale() => Animal(
    (-.232, -.090), (-.240, .010), (-.196, .084), (-.110, .120), (-.010, .100), (.070, .030), (.128, .004), (.130, .086), (.070, .150), (.112, .188), (.176, .140), (.236, .176), (.262, .132), (.202, .076), (.194, -.036),
    (.140, -.126), (.030, -.172), (-.130, -.172))
    .Add(Layer([(-.231, -.076), (-.120, -.064), (.020, -.080), (.100, -.137), (.028, -.166), (-.128, -.166), (-.221, -.098)], Tint.Light), Ball(.020, Ink, 7, 4).Move(-.150, .006, .060), Ball(.020, Ink, 7, 4).Move(-.150, .006, -.060));

  private static Mesh Turtle() => Animal(
    (-.246, -.024), (-.240, .030), (-.196, .052), (-.150, .024), (-.100, .000), (.160, -.040), (.236, -.082), (.184, -.108), (.182, -.180), (.088, -.180), (.076, -.110), (-.046, -.110), (-.058, -.180), (-.152, -.180), (-.154, -.092), (-.204, -.062))
    .Add(Layer([(-.160, -.064), (-.140, .040), (-.076, .126), (.020, .156), (.116, .122), (.176, .036), (.196, -.064)], Tint.Shade));

  private static Mesh Elephant() => Animal(
    (-.236, -.150), (-.190, -.164), (-.166, -.060), (-.128, -.036), (-.126, -.186), (-.026, -.186), (-.016, -.092), (.084, -.092), (.094, -.186), (.194, -.186), (.204, -.010), (.184, .090), (.110, .150), (-.010, .160), (-.066, .134),
    (-.120, .166), (-.194, .136), (-.226, .050))
    .Add(Layer([(-.110, .104), (-.030, .110), (.016, .050), (-.004, -.030), (-.060, -.062), (-.112, -.010)], Tint.Shade));

  private static Mesh Fox() => Animal(
    (-.250, .024), (-.174, .084), (-.168, .172), (-.118, .122), (-.074, .168), (-.060, .070), (.050, .054), (.096, .062), (.106, .140), (.152, .220), (.222, .250), (.266, .172), (.262, .070), (.214, -.014), (.140, -.050), (.146, -.186), (.062, -.186), (.046, -.074),
    (-.060, -.074), (-.074, -.186), (-.156, -.186), (-.150, -.050), (-.190, -.018))
    .Add(Layer([(.128, .164), (.158, .214), (.220, .242), (.258, .172), (.256, .124), (.212, .160), (.176, .124)], Tint.Light));

  /// <summary>A seat that is still free.</summary>
  private static Mesh Stool() {
    var m = Mesh.Of(Lathe(12, Oak, .014, (.176, .070), (.186, .130)).Smooth(false), Lathe(12, Crimson, .022, (.160, .126), (.168, .176)).Smooth(false));
    // Four legs, turned so that none of them hides behind another.
    for (var i = 0; i < 4; i++) {
      var (sin, cos) = Math.SinCos(((i * 90) + 66) * Math.PI / 180);
      m.Add(Tube((sin * .118, .080, cos * .118), (sin * .196, -.210, cos * .196), .026, Walnut, 6, .021));
    }
    return m.Add(Torus(.150, .014, Walnut.Light, 12, 5).Lift(-.080)).Tip(12);
  }

  /// <summary>Two boards on a post: there is more than one way to go.</summary>
  private static Mesh Signpost() {
    static Mesh Board(Paint paint) => Plate([(-.150, -.048), (.110, -.048), (.176, 0), (.110, .048), (-.150, .048)], .040, paint, .010);
    return Mesh.Of(
      Lathe(7, Walnut, .010, (.034, -.220), (.028, .206)).Smooth(false), Ball(.040, Brass, 8, 5).Lift(.226), Lathe(9, Moss, .014, (.136, -.250), (.120, -.214), (.050, -.184)).Smooth(false),
      Board(Birch).Move(.034, .130, .040), Board(Sea).Mirror().Outward().Move(-.034, .010, .040));
  }

  private static Mesh Crown() {
    var m = Plate([(-.190, -.110), (.190, -.110), (.226, .110), (.112, .010), (0, .160), (-.112, .010), (-.226, .110)], .110, Gold, .022);
    m.Add(Shapes.Block(.396, .060, .130, Brass, .012).Lift(-.108), Ball(.036, Gold.Light, 7, 5).Move(0, .176, 0), Ball(.030, Gold.Light, 7, 5).Move(.232, .126, 0), Ball(.030, Gold.Light, 7, 5).Move(-.232, .126, 0));
    return m.Add(Rock(.040, .044, .026, 9, 2, Crimson, .004, .05).Move(0, -.010, .058), Rock(.026, .030, .020, 9, 3, Sea, .004, .05).Move(.110, -.040, .058), Rock(.026, .030, .020, 9, 4, Sea, .004, .05).Move(-.110, -.040, .058));
  }

  private static Mesh Book() => Mesh.Of(
    Shapes.Block(.330, .420, .044, Brick, .014).Move(.010, 0, .058), Shapes.Block(.300, .384, .090, Cream, .006).Move(.004, 0, 0), Shapes.Block(.330, .420, .036, Brick.Shade, .014).Move(.010, 0, -.060), Shapes.Block(.052, .425, .166, Brick.Shade, .014).Move(-.146, 0, 0),
    Plate(Shapes.Star(8, .096, .044), .022, Gold, .006).Move(.030, .020, .086), Shapes.Block(.230, .018, .014, Gold, .003).Move(.030, -.150, .082), Hull(Crimson, .003, (.080, -.190, .010), (.126, -.190, .010), (.080, -.270, .010), (.126, -.270, .010), (.103, -.190, .024))).Turn(-16);

  private static Mesh Map() {
    var m = new Mesh();
    // Three folds, the middle one turned the other way.
    for (var i = -1; i <= 1; i++) {
      var fold = Mesh.Of(Shapes.Block(.158, .350, .020, i == 0 ? Straw.Shade : Straw, .004));
      if (i == -1) fold.Add(Plate([(-.060, -.120), (.050, -.140), (.070, .010), (.010, .080), (-.066, .040)], .012, Moss, .002).Move(0, 0, .012));
      if (i == 0) foreach (var y in (double[])[-.070, -.010, .050]) fold.Add(Shapes.Block(.020, .034, .012, Brick, .002).Roll(-30).Move((y * .5) - .010, y, .012));
      if (i == 1) foreach (var a in (double[])[45, -45]) fold.Add(Shapes.Block(.120, .030, .014, Crimson, .003).Roll(a).Move(0, .070, .014));
      m.Add(fold.Turn(i == 0 ? -24 : 24).Move(i * .146, i == 0 ? .012 : 0, 0));
    }
    return m;
  }

  private static Mesh Chronicle() {
    var m = Mesh.Of(Shapes.Block(.270, .330, .018, Cream, .003));
    foreach (var s in (int[])[-1, 1]) m.Add(Lathe(9, Straw, .008, (.040, -.150), (.040, .150)).Smooth(false).Roll(90).Move(0, s * .178, .016), Lathe(8, Walnut, .005, (.020, -.200), (.020, .200)).Smooth(false).Roll(90).Move(0, s * .178, .016));
    foreach (var (y, w, x) in ((double, double, double)[])[(.096, .150, -.030), (.040, .200, 0), (-.016, .180, -.010), (-.072, .110, -.045)]) m.Add(Shapes.Block(w, .024, .010, Walnut, .002).Move(x, y, .010));
    return m.Add(Rock(.040, .040, .016, 9, 3, Crimson, .004, .05).Move(.080, -.086, .014));
  }

  private static Mesh Bubble() {
    (double, double)[] shape(double k, double dy) => [(-.150 * k, .150 + dy), (.160 * k, .150 + dy), (.206 * k, .096), (.200 * k, -.040), (.150 * k, -.086 - dy), (.010, -.086 - dy), (-.110, -.196 - (dy * 2)), (-.092, -.086 - dy), (-.160 * k, -.082 - dy), (-.206 * k, -.036), (-.196 * k, .104)];
    var m = Mesh.Of(Plate(shape(1.07, .014), .070, Walnut, .012), Plate(shape(.97, -.008), .060, Cream, .012).Move(0, 0, .026));
    foreach (var x in (int[])[-1, 0, 1]) m.Add(Shapes.Block(.054, .054, .024, Ink, .012).Move(x * .092, .030, .060));
    return m;
  }

  private static Mesh Spyglass() => Mesh.Of(
    Lathe(10, Brass, .008, (.062, -.250), (.062, -.200)).Smooth(false), Lathe(10, Walnut, .006, (.050, -.200), (.054, -.060)).Smooth(false), Lathe(10, Brass, .008, (.070, -.060), (.070, -.016)).Smooth(false),
    Lathe(10, Oak, .006, (.066, -.016), (.074, .160)).Smooth(false), Lathe(10, Brass, .010, (.094, .160), (.104, .250)).Smooth(false), Lathe(10, Sky.Light, 0, (.080, .252), (0, .256)).Smooth(false)).Tip(28).Roll(-52);

  private static Mesh Bell() => Mesh.Of(
    Lathe(10, Gold, .010, (.196, -.150), (.196, -.112), (.150, -.060), (.122, .070), (.070, .146), (.030, .160)).Smooth(false), Torus(.040, .016, Brass, 10, 5).Tip(90).Lift(.196), Ball(.050, Brass, 8, 5).Lift(-.168)).Roll(14);

  private static Mesh Flag() {
    var m = Mesh.Of(Lathe(7, Walnut, .006, (.022, -.250), (.018, .240)).Smooth(false).Move(-.130, 0, 0), Ball(.034, Gold, 7, 5).Move(-.130, .252, 0));
    // The cloth waves in three planes.
    (double X, double Z)[] path = [(-.112, 0), (0, .046), (.096, -.010), (.206, .034)];
    for (var i = 0; i + 1 < path.Length; i++) {
      var (a, b) = (path[i], path[i + 1]);
      double la = .214 - (i * .010), lb = la - .010, da = .012 - (i * .010), db = da - .010;
      m.Add(Hull(i == 1 ? Snow.Shade : Snow, .003, (a.X, da + (la * .92), a.Z + .012), (a.X, da - .020, a.Z + .012), (b.X, db + (lb * .92), b.Z + .012), (b.X, db - .020, b.Z + .012), (a.X, da + (la * .92), a.Z - .012), (a.X, da - .020, a.Z - .012), (b.X, db + (lb * .92), b.Z - .012), (b.X, db - .020, b.Z - .012)));
    }
    return m;
  }

  private static Mesh Door() {
    (double, double)[] arch(double w, double h) => [(-w, -.210), (w, -.210), (w, h - .110), (w * .62, h - .024), (0, h), (-w * .62, h - .024), (-w, h - .110)];
    var m = Mesh.Of(Plate(arch(.178, .236), .070, Granite, .016), Plate(arch(.120, .178), .020, Ink, .002).Move(0, 0, .030));
    var leaf = Mesh.Of(Plate(arch(.116, .172), .036, Oak, .010));
    foreach (var y in (double[])[-.130, .060]) leaf.Add(Shapes.Block(.236, .030, .050, Iron, .006).Lift(y));
    leaf.Add(Ball(.024, Gold, 7, 5).Move(.078, -.030, .030));
    return m.Add(leaf.Move(.116, 0, 0).Turn(-38).Move(-.116, 0, .046));
  }

  private static Mesh Hourglass() {
    var m = Mesh.Of(Lathe(10, Walnut, .012, (.150, -.226), (.150, -.176)).Smooth(false), Lathe(10, Walnut, .012, (.150, .176), (.150, .226)).Smooth(false));
    m.Add(Lathe(9, Sky.Light, 0, (.104, -.174), (.116, -.110), (.022, 0), (.116, .110), (.104, .174)).Smooth(false), Lathe(9, Gold, 0, (.112, -.172), (.122, -.120), (.030, -.052), (0, -.050)).Smooth(false), Lathe(9, Gold, 0, (.026, .006), (.100, .086), (0, .090)).Smooth(false).Scale(1.16, 1, 1.16));
    for (var i = 0; i < 3; i++) m.Add(Shapes.Block(.026, .360, .026, Oak, .006).Move(0, 0, .130).Turn((i * 120) + 60));
    return m;
  }

  private static Mesh Trophy() => Mesh.Of(
    Shapes.Block(.190, .070, .150, Walnut, .014).Lift(-.200), Lathe(10, Gold, .008, (.080, -.166), (.034, -.140), (.030, -.076), (.100, -.030), (.158, .070), (.164, .176), (.140, .176), (.120, .080)).Smooth(false), Lathe(10, Brass, 0, (.134, .140), (0, .141)).Smooth(false),
    Tube(Curve(3, (.140, .130, 0), (.232, .130, 0), (.220, .020, 0), (.110, -.004, 0)), [.018], Brass, 6), Tube(Curve(3, (-.140, .130, 0), (-.232, .130, 0), (-.220, .020, 0), (-.110, -.004, 0)), [.018], Brass, 6), StarToken(.060, .024, Cream).Move(0, .070, .150));

  private static Mesh Lock() => Mesh.Of(
    Tube(Curve(3, (-.092, -.010, 0), (-.092, .100, 0), (0, .196, 0), (.092, .100, 0), (.092, -.010, 0)), [.030], Steel, 7), Shapes.Block(.300, .240, .120, Brass, .026).Lift(-.096), Shapes.Block(.216, .160, .020, Gold, .010).Move(0, -.096, .060), Shapes.Block(.050, .050, .016, Ink, .010).Move(0, -.070, .070), Shapes.Block(.026, .070, .016, Ink, .004).Move(0, -.110, .070));

  /// <summary>A box camera: walnut and leather, with a brass lens and a bellows that has seen a lot.</summary>
  private static Mesh Camera() => Mesh.Of(
    Shapes.Block(.380, .260, .150, Walnut, .024).Lift(-.020), Shapes.Block(.392, .050, .162, Brass, .012).Lift(-.140), Shapes.Block(.392, .040, .162, Brass, .012).Lift(.104),
    Shapes.Block(.120, .070, .110, Walnut.Light, .014).Move(-.020, .150, 0), Shapes.Block(.064, .040, .020, Ink, .006).Move(-.020, .152, .054), Peg(.026, .040, Crimson, .006, 8).Move(.130, .120, 0),
    Lathe(16, Iron, .008, (.112, 0), (.104, .040)).Tip(90).Move(-.010, -.016, .074), Lathe(16, Brass, .008, (.092, 0), (.092, .050), (.076, .062)).Tip(90).Move(-.010, -.016, .106),
    Lathe(14, Navy, .004, (.070, 0), (.050, .016), (0, .024)).Smooth(true).Tip(90).Move(-.010, -.016, .160), Ball(.014, Snow, 7, 4).Move(-.036, .012, .176),
    Shapes.Block(.050, .034, .014, GlowSpirit, .006).Move(.138, .056, .078)).Turn(-14);

  private static Mesh Robot() => Mesh.Of(
    Shapes.Block(.330, .256, .230, Steel, .034).Lift(-.030), Shapes.Block(.262, .130, .030, Ink, .014).Move(0, -.004, .110), Shapes.Block(.056, .056, .020, GlowSpirit, .014).Move(-.066, 0, .126), Shapes.Block(.056, .056, .020, GlowSpirit, .014).Move(.066, 0, .126),
    Shapes.Block(.050, .110, .110, Brass, .014).Move(-.186, -.020, 0), Shapes.Block(.050, .110, .110, Brass, .014).Move(.186, -.020, 0), Peg(.014, .090, Iron, .003, 6).Lift(.096), Ball(.036, Crimson, 8, 5).Lift(.204), Shapes.Block(.130, .022, .016, Iron, .003).Move(0, -.112, .114));

  private static Mesh Sapling() => Mesh.Of(
    Rock(.190, .080, .150, 16, 3, Mud, .010, .08).Lift(-.170), Tube(Curve(3, (0, -.150, 0), (.016, -.030, 0), (0, .080, 0)), [.026, .024, .022, .020, .018, .016, .014], Oak, 6),
    Hull(Leaf, .006, (0, .050, 0), (.090, .150, .020), (.200, .176, 0), (.150, .070, .030), (.120, .110, .052), (.100, .110, -.030)), Hull(Moss, .006, (0, .040, 0), (-.090, .130, .020), (-.196, .150, 0), (-.150, .044, .030), (-.120, .090, .052), (-.100, .090, -.030)),
    Hull(Leaf.Light, .006, (0, .070, 0), (.060, .170, .010), (.010, .270, 0), (-.056, .180, .010), (0, .170, .050), (0, .170, -.030)));

  private static Mesh Torch() => Mesh.Of(
    Lathe(7, Walnut, .008, (.030, -.250), (.044, .020)).Smooth(false), Lathe(8, Iron, .008, (.060, .010), (.078, .070)).Smooth(false), Lathe(7, GlowLava, 0, (.070, .070), (.110, .130), (.080, .220), (.020, .300), (0, .330)).Smooth(false), Lathe(6, GlowFire, 0, (.060, .076), (.080, .120), (.040, .200), (0, .240)).Smooth(false).Move(.012, 0, .050)).Roll(-14);

  private static Mesh Hammer() => Mesh.Of(
    Shapes.Block(.050, .420, .050, Oak, .012).Lift(-.050), Shapes.Block(.290, .130, .130, Iron, .024).Lift(.150), Shapes.Block(.050, .150, .150, Steel, .016).Move(.150, .150, 0), Shapes.Block(.050, .150, .150, Steel, .016).Move(-.150, .150, 0), Shapes.Block(.062, .090, .062, Crimson, .010).Lift(-.216)).Roll(-34);

  private static Mesh Ice() => Mesh.Of(Crystal(.090, .400, Sky, 6).Lift(-.200), Crystal(.066, .270, Paints.Ice, 6).Roll(28).Move(-.080, -.190, .040), Crystal(.060, .240, GlowFrost, 6).Roll(-32).Move(.084, -.190, .046), Rock(.190, .050, .130, 14, 2, Snow, .008, .06).Lift(-.200));

  /// <summary>A drop as big as a fist, falling.</summary>
  private static Mesh Drop(double size) => Lathe(7, Sea, .002, (0, -.070), (.046, -.046), (.056, -.008, Sea.Light), (.034, .040), (0, .096)).Smooth(false).Scale(size);

  /// <summary>Full to the brim, and about to be emptied on somebody's lawn.</summary>
  private static Mesh Bucket() => Mesh.Of(
    Mesh.Of(Lathe(9, Oak, .008, (.112, -.190), (.170, .096, Oak), (.150, .100, Walnut), (.146, .062, Sea.Light), (0, .070)).Smooth(false), Lathe(9, Iron, .005, (.128, -.144), (.138, -.106)).Smooth(false), Lathe(9, Iron, .005, (.164, .012), (.174, .052)).Smooth(false),
      Tube(Curve(4, (-.170, .070, 0), (-.150, .200, -.030), (0, .262, -.040), (.150, .200, -.030), (.170, .070, 0)), [.013], Iron, 5, false), Shapes.Block(.110, .036, .036, Birch, .010).Move(0, .262, -.040)).Roll(-34).Move(-.040, .020, 0),
    Hull(Sea, .010, (.060, .110, -.060), (.060, .110, .070), (.150, .060, -.070), (.150, .060, .070), (.200, -.050, -.040), (.200, -.050, .050), (.150, -.040, -.020), (.150, -.040, .040), (.186, -.150, .010)).Repaint((_, n, p) => n.Y > .3 ? Sea.Light : p),
    Drop(.62).Move(.226, -.170, .030), Drop(.44).Move(.150, -.200, .050));

  /// <summary>It has seen a lot of puddles.</summary>
  private static Mesh Sponge() {
    var m = Shapes.Block(.350, .200, .200, Mustard, .034).Whittle(.012, 4).Lift(.030);
    foreach (var (x, y, r) in ((double, double, double)[])[(-.110, .070, .030), (-.030, .000, .024), (.060, .080, .026), (.116, .010, .032), (-.120, -.020, .020), (.020, -.036, .018), (-.024, .092, .018)]) m.Add(Lathe(7, Mustard.Shade, 0, (r, 0), (r * .8, .004)).Smooth(false).Tip(90).Move(x, y + .010, .098));
    // Foam on top, and what it can't hold any more below.
    foreach (var (x, z, r) in ((double, double, double)[])[(-.100, .030, .046), (-.030, .050, .036), (-.056, -.030, .052), (.040, .010, .030)]) m.Add(Ball(r, Snow, 9, 6).Move(x, .140 + (r * .4), z));
    return m.Add(Drop(.80).Move(-.080, -.170, .040), Drop(.60).Move(.060, -.140, .030), Drop(.46).Move(.130, -.190, .030)).Roll(-6);
  }

  private static Mesh WateringCan() {
    var m = Mesh.Of(Lathe(9, Teal, .010, (.130, -.180), (.140, .040), (.116, .070), (.092, .074, Teal.Shade), (.088, .050, Sea.Light), (0, .056)).Smooth(false), Lathe(9, Brass, .005, (.142, -.130), (.144, -.098)).Smooth(false),
      Tube([(.110, -.110, 0), (.190, -.020, 0), (.268, .112, 0)], [.036, .028, .022], Teal, 7, false), Lathe(9, Brass, .006, (.026, 0), (.066, .040), (.060, .052)).Smooth(false).Roll(-38).Move(.262, .104, 0),
      Tube(Curve(3, (-.128, -.090, 0), (-.236, -.020, 0), (-.200, .120, 0), (-.060, .150, 0), (.040, .078, 0)), [.017], Brass, 6, false));
    foreach (var (x, y, s) in ((double, double, double)[])[(.336, .010, .46), (.300, -.080, .40), (.372, -.110, .52), (.322, -.196, .40)]) m.Add(Drop(s).Move(x, y, .010));
    return m.Move(-.060, .040, 0);
  }

  /// <summary>The core of an apple, and three guests who are not done with it.</summary>
  private static Mesh Leftovers() {
    var m = Mesh.Of(Lathe(9, Crimson, .008, (.040, -.200), (.112, -.180), (.122, -.140, Crimson), (.070, -.104, Cream), (.052, -.020, Cream), (.066, .066, Cream), (.126, .096, Crimson), (.112, .146), (.034, .160)).Smooth(false),
      Tube((0, .150, 0), (.030, .238, 0), .013, Walnut, 5), Hull(Leaf, .005, (.010, .180, 0), (.080, .236, .016), (.142, .226, 0), (.090, .180, .020), (.080, .200, .040)), Ball(.014, Walnut, 6, 4).Scale(.8, 1.4, .6).Move(.004, -.010, .050));
    foreach (var (x, y, z, r, s) in ((double, double, double, double, int)[])[(-.114, -.010, .036, .066, 1), (.112, .010, .026, .052, -1), (.084, -.100, .099, .042, -1)]) {
      m.Add(Rock(r, r * .92, r, 24, 6 + (int)(r * 100), GlowToxic, .003, .06).Move(x, y, z));
      foreach (var e in (int[])[-1, 1]) m.Add(Ball(r * .30, Snow, 7, 5).Move(x + (s * r * .18) + (e * r * .34), y + (r * .30), z + (r * .78)), Ball(r * .15, Ink, 6, 4).Move(x + (s * r * .30) + (e * r * .34), y + (r * .30), z + (r * 1.02)));
    }
    return m;
  }

  private static Mesh Bomb() => Mesh.Of(
    Rock(.176, .176, .176, 30, 6, Ink, .012, .03).Lift(-.040), Lathe(8, Iron, .008, (.054, .110), (.054, .160)).Smooth(false), Tube(Curve(3, (0, .150, 0), (.020, .210, 0), (.080, .230, 0), (.120, .200, 0)), [.014], Birch, 5), Plate(Shapes.Star(6, .066, .028), .030, GlowFire, .006).Move(.130, .196, 0),
    Hull(GlowToxic, .006, (0, -.110, .150), (.070, -.040, .150), (-.070, -.040, .150), (0, .030, .150), (0, -.040, .186)));

  private static Mesh Campfire() {
    var m = Mesh.Of(
      Plate([(-.110, -.150), (.110, -.150), (.158, -.040), (.128, .070), (.086, .010), (.052, .130), (.004, .270), (-.056, .120), (-.090, .040), (-.120, .104), (-.158, -.030)], .100, GlowLava, .024).Lift(.010),
      Plate([(-.070, -.140), (.070, -.140), (.092, -.060), (.052, -.014), (.030, .054), (-.002, .130), (-.038, .040), (-.074, .004), (-.092, -.064)], .070, GlowFire, .018).Move(0, .010, .046));
    // Two logs crossed under the flames, stones around them.
    foreach (var s in (int[])[-1, 1]) m.Add(Lathe(7, Walnut, .010, (.044, -.196, Birch), (.044, -.190, Walnut), (.044, .190, Birch), (.044, .196)).Smooth(false).Roll(90 + (s * 20)).Move(0, -.136, .056 + (s * .034)));
    foreach (var (x, y, r, seed) in ((double, double, double, int)[])[(-.190, -.214, .054, 3), (-.074, -.226, .058, 7), (.060, -.226, .054, 5), (.180, -.214, .058, 9)]) m.Add(Rock(r * 1.15, r * .84, r, 12, seed, Granite, .008, .08).Move(x, y, .120 - (Math.Abs(x) * .3)));
    return m;
  }

  private static Mesh Medal() {
    var m = new Mesh();
    // A ribbon with a pale stripe, folded behind the disc.
    foreach (var s in (int[])[-1, 1]) m.Add(Plate([(s * .040, .262), (s * .150, .262), (s * .066, -.010), (s * -.044, -.010)], .030, Tint, .008).Move(0, 0, s * .012), Plate([(s * .082, .256), (s * .108, .256), (s * .024, -.004), (s * -.002, -.004)], .042, Cream, .003).Move(0, 0, s * .012));
    return m.Add(Shapes.Block(.330, .044, .060, Brass, .012).Lift(.256), Disc(.168, .054, Brass, .014, 12).Move(0, -.094, .010), Disc(.136, .012, Gold, .005, 12).Move(0, -.094, .062), Plate(Shapes.Star(5, .110, .052), .040, Gold.Light, .012).Move(0, -.098, .080));
  }

  private static Mesh Potion() => Mesh.Of(
    Lathe(9, Sky.Light, .008, (.100, -.230, Magenta), (.184, -.150, Magenta), (.198, -.070, Magenta.Light), (.192, -.034, Sky.Light), (.164, .016), (.076, .080), (.058, .100), (.058, .160), (.084, .170), (.084, .200)).Smooth(false), Lathe(8, Oak, .010, (.054, .190), (.062, .262)).Smooth(false),
    Lathe(9, Brass, .005, (.070, .096), (.070, .120)).Smooth(false), Shapes.Block(.144, .046, .030, Cream, .010).Move(0, -.096, .190), Shapes.Block(.046, .144, .030, Cream, .010).Move(0, -.096, .190),
    Hull(Snow, .003, (-.140, -.020, .096), (-.112, .014, .098), (-.150, -.060, .110), (-.128, -.056, .130), (-.108, -.010, .124))).Roll(-10);

  private static Mesh Horn() {
    var path = Curve(3, (-.250, .060, .010), (-.190, -.060, .020), (-.070, -.130, .020), (.070, -.080, .010), (.170, .080, .000));
    double[] radii = [.018, .024, .030, .036, .043, .050, .058, .066, .074, .083, .092, .102, .112];
    V3 end = path[^1], along = (path[^1] - path[^2]).Unit;
    var m = Mesh.Of(Tube(path, radii, Cream, 9, false), Lathe(9, Brass, .008, (.112, -.020), (.128, .006), (.130, .050), (.112, .056)).Smooth(false).Aim(along).Move(end), Lathe(9, Ink, 0, (.106, .054), (0, .058)).Smooth(false).Aim(along).Move(end), Lathe(8, Brass, .005, (.030, -.010), (.034, .016), (.024, .030)).Smooth(false).Aim(path[0] - path[1]).Move(path[0]));
    foreach (var i in (int[])[4, 9]) m.Add(Lathe(9, Tint, .006, (radii[i] * 1.12, -.020), (radii[i] * 1.16, .020)).Smooth(false).Aim(path[i + 1] - path[i - 1]).Move(path[i]));
    // Strap it hangs from.
    return m.Add(Tube(Curve(3, path[4], (-.120, .110, .000), (.000, .190, -.010), (.100, .110, -.010), path[9]), [.014], Walnut, 5, false)).Turn(18).Lift(.020);
  }

  private static Mesh Magnifier() => Mesh.Of(
    Torus(.146, .032, Brass, 14, 6).Tip(90).Smooth(false), Lathe(14, Sky.Light, 0, (.138, 0), (.090, .018), (0, .024)).Smooth(false).Tip(90), Hull(Snow, .003, (-.094, .030, .014), (-.066, .076, .014), (-.026, .098, .014), (-.040, .070, .024), (-.076, .026, .024), (-.034, .084, .026)),
    Lathe(8, Brass, .006, (.030, -.216), (.034, -.166)).Smooth(false), Lathe(8, Walnut, .012, (.040, -.388), (.044, -.300), (.034, -.212)).Smooth(false), Ball(.040, Brass, 8, 5).Smooth(false).Lift(-.392)).Lift(.100).Roll(-42);

  private static Mesh Starfish() {
    var arms = new List<(double, double)>();
    for (var i = 0; i < 5; i++) {
      // Plump arms with a blunt tip.
      foreach (var (a, r) in ((double, double)[])[(-9, .222), (0, .248), (9, .222), (36, .104)]) arms.Add((Math.Sin(((i * 72) + a) * Math.PI / 180) * r, Math.Cos(((i * 72) + a) * Math.PI / 180) * r));
    }
    var m = Plate([.. arms], .084, Coral, .030);
    for (var i = 0; i < 5; i++) foreach (var (d, r) in ((double, double)[])[(.082, .024), (.136, .020), (.184, .015)]) m.Add(Ball(r, Cream, 7, 4).Scale(1, 1, .7).Smooth(false).Move(0, d, .044).Roll(i * 72));
    return m.Add(Ball(.036, Cream, 8, 5).Scale(1, 1, .6).Smooth(false).Move(0, 0, .046)).Roll(-12);
  }

  private static Mesh Axe() => Mesh.Of(
    Plate([(-.026, -.300), (.030, -.300), (.024, -.040), (.034, .230), (-.030, .230), (-.030, -.040)], .056, Oak, .014), Shapes.Block(.080, .030, .072, Walnut, .010).Lift(-.292),
    Hull(Steel, .006, (-.090, .196, -.034), (-.090, .196, .034), (-.090, .090, -.034), (-.090, .090, .034), (.050, .196, -.034), (.050, .196, .034), (.050, .100, -.034), (.050, .100, .034), (.120, .230, 0), (.120, .056, 0)),
    Hull(Steel.Light, .004, (.110, .222, -.014), (.110, .222, .014), (.110, .064, -.014), (.110, .064, .014), (.196, .276, 0), (.222, .146, 0), (.196, .008, 0)), Shapes.Block(.050, .124, .080, Crimson, .008).Move(0, .144, 0)).Roll(-34).Move(-.030, .000, 0);

  private static Mesh Snowflake() {
    var m = Mesh.Of(Plate(Circle(.070, 6, 0), .070, Paints.Ice, .014));
    for (var i = 0; i < 6; i++) {
      var arm = Mesh.Of(Plate([(-.027, .040), (.027, .040), (.027, .208), (0, .252), (-.027, .208)], .054, Sky, .011));
      foreach (var s in (int[])[-1, 1]) arm.Add(Plate([(-.022, 0), (.022, 0), (.022, .072), (0, .100), (-.022, .072)], .046, Sky, .009).Roll(s * 56).Lift(.132));
      m.Add(arm.Roll(i * 60));
    }
    return m.Add(Rock(.040, .040, .040, 12, 4, GlowFrost, .004, .04).Move(0, 0, .030)).Roll(12);
  }

  private static Mesh Note() {
    var m = Mesh.Of(Plate([(-.136, -.160), (-.078, -.160), (-.078, .086), (.110, .136), (.110, -.110), (.168, -.110), (.168, .264), (-.136, .184)], .076, Violet, .014));
    foreach (var (x, y) in ((double, double)[])[(-.156, -.172), (.092, -.122)]) m.Add(Lathe(9, Violet, .014, (.086, -.040), (.086, .040)).Smooth(false).Tip(90).Scale(1.10, .80, 1).Roll(20).Move(x, y, 0));
    return m.Add(Plate([(-.1385, .096), (-.078, .100), (.110, .150), (.1705, .160), (.1705, .186), (-.1385, .108)], .086, Violet.Light, .004)).Move(.020, -.030, 0);
  }

  private static Mesh Gear() {
    var teeth = new List<(double, double)>();
    for (var i = 0; i < 8; i++) foreach (var (a, r) in ((double, double)[])[(-15, .176), (-9.5, .244), (9.5, .244), (15, .176)]) teeth.Add((Math.Sin(((i * 45) + a) * Math.PI / 180) * r, Math.Cos(((i * 45) + a) * Math.PI / 180) * r));
    return Mesh.Of(Plate([.. teeth], .090, Brass, .016), Lathe(12, Gold, .010, (.146, 0), (.140, .020)).Smooth(false).Tip(90).Move(0, 0, .040), Lathe(10, Walnut, .010, (.094, 0), (.090, .018)).Smooth(false).Tip(90).Move(0, 0, .056), Lathe(8, Ink, 0, (.048, 0), (0, .001)).Smooth(false).Tip(90).Move(0, 0, .0745)).Roll(11);
  }

  private static Mesh Anchor() {
    var m = Mesh.Of(Shapes.Block(.056, .390, .056, Steel, .014).Lift(-.030), Shapes.Block(.236, .050, .058, Walnut, .012).Lift(.096), Torus(.052, .020, Brass, 10, 5).Smooth(false).Tip(90).Lift(.224),
      Tube(Curve(3, (-.200, -.080, 0), (-.150, -.186, 0), (0, -.236, 0), (.150, -.186, 0), (.200, -.080, 0)), [.024, .030, .034, .036, .038, .040, .042, .040, .038, .036, .034, .030, .024], Steel, 6, false));
    foreach (var s in (int[])[-1, 1]) m.Add(Hull(Steel.Light, .006, (s * .236, .030, 0), (s * .124, -.092, .020), (s * .124, -.092, -.020), (s * .262, -.120, .020), (s * .262, -.120, -.020), (s * .200, -.100, .032), (s * .200, -.100, -.032)));
    return m.Roll(-14);
  }
}
