using ModelForge.Kit;
using static ModelForge.Kit.Paints;
using static ModelForge.Kit.Shapes;

namespace ModelForge.Models;

/// <summary>What is on the game table and does something when it's touched, in as many parts as move on their own.</summary>
public static class TableParts {
  public static IEnumerable<Model> All() {
    yield return new Model("table/candle", Candle());
    yield return new Model("table/flame", Flame()) { Grounded = false, Wash = 0 };
    yield return new Model("table/compass_case", CompassCase());
    yield return new Model("table/compass_needle", CompassNeedle()) { Grounded = false, Wash = .3 };
    yield return new Model("table/meeple", Table.Meeple(Tint)) { Grounded = false };
    yield return new Model("table/deck", Deck());
    yield return new Model("table/card", Card()) { Grounded = false, Wash = .3 };
    yield return new Model("table/notebook_pages", NotebookPages());
    yield return new Model("table/notebook_cover", NotebookCover()) { Grounded = false, Wash = .4 };
    yield return new Model("fx/wisp", Wisp()) { Grounded = false, Wash = 0 };
    foreach (var (name, build) in ((string, Func<Mesh>)[])[("a", () => Slab(Circle(.045, 8), .010, Tint, 0)), ("b", () => Box(.078, .010, .078, Tint, 0)), ("c", () => Box(.130, .010, .040, Tint, 0))])
      yield return new Model("fx/confetti_" + name, build().Lift(-.005)) { Grounded = false, Wash = 0 };
  }

  /// <summary>Smoke or steam, one high and one wide: <c>wisp.gdshader</c> gives it a shape and takes it up.</summary>
  private static Mesh Wisp() => Lathe(9, Snow, 0, [.. Enumerable.Range(0, 21).Select(i => new Ring(i is 0 or 20 ? 0 : .5 * Math.Pow(Math.Sin(Math.PI * i / 20), .55), i / 20.0))]);

  // Candle ------------------------------------------------------------------------------------------------------

  /// <summary>How high the wick ends: the flame starts a little below.</summary>
  private const double WICK = .985;

  /// <summary>The wax has melted more on one side.</summary>
  private static V3 Slanted(V3 p) => p with { Y = p.Y + (Math.Clamp((p.Y - .60) / .30, 0, 1) * p.X * .24) };

  /// <summary>A candle that has seen some long evenings, in a brass saucer with a ring to carry it.</summary>
  private static Mesh Candle() {
    var wax = Lathe(18, Cream, .016, (.136, .180), (.135, .270), (.134, .300), (.132, .420), (.131, .600), (.130, .780), (.130, .900), (.106, .918), (.066, .884), (0, .876));
    // It runs down in drops that got cold on the way.
    foreach (var (turn, length, r) in ((double, double, double)[])[(8, .36, .036), (50, .15, .030), (112, .46, .038), (158, .12, .026), (206, .22, .032), (262, .32, .034), (318, .10, .028)])
      wax.Add(Lathe(9, Cream.Light, 0, (0, .900 - length - (r * .9)), (r * .80, .900 - length - (r * .5)), (r, .900 - length + (r * .3)), (r * .72, .900 - (length * .62)), (r * .74, .900 - (length * .3)), (r * 1.15, .900), (r * .70, .922), (0, .926)).Scale(1, 1, .62).Move(0, 0, .120).Turn(turn));
    wax.Map(Slanted);
    var m = Mesh.Of(wax,
      Lathe(24, Brass, .010, (.230, 0), (.300, .016), (.400, .078), (.424, .112), (.396, .116), (.290, .050), (.170, .040)),
      Lathe(18, Brass, .010, (.170, .036), (.184, .070), (.158, .110), (.158, .200), (.186, .236), (.176, .262), (.142, .262)),
      Tube(Curve(3, (0, .860, 0), (.004, .930, .002), (.022, WICK, .008)), [.015, .014, .013, .012, .011, .010, .009], Ink, 6));
    // Some of it has got to the saucer.
    m.Add(Dome(.082, Cream, 12, 4, .30).Scale(1.15, 1, .85).Move(.215, .050, .130), Dome(.045, Cream, 10, 3, .34).Move(.105, .046, .222), Dome(.052, Cream, 10, 3, .34).Move(-.180, .046, .165));
    return m.Add(Torus(.104, .025, Brass, 18, 8).Tip(90).Turn(90).Move(0, .118, -.510), Block(.056, .038, .090, Brass, .010).Move(0, .106, -.408));
  }

  /// <summary>Blue at the wick, white in the middle, gold at the tip. How much it moves grows with the height.</summary>
  private static Mesh Flame() => Lathe(12, GlowFire, 0,
      (0, 0, GlowLava), (.034, .020, GlowLava), (.058, .058, GlowFire), (.074, .105, GlowWindow), (.076, .145, GlowPearl), (.068, .195, GlowPearl), (.050, .255, GlowWindow), (.029, .320, GlowWindow), (.012, .378, GlowFire), (0, .425))
    .Wind(p => Math.Pow(p.Y / .425, 1.5));

  // Compass -----------------------------------------------------------------------------------------------------

  private static Mesh CompassCase() {
    var m = Table.CompassFace();
    return m.Add(Lathe(10, Gold, .003, (.034, .154), (.030, .170), (.012, .174)));
  }

  /// <summary>It looks for the north along +Z, and turns around its middle.</summary>
  private static Mesh CompassNeedle() => Mesh.Of(
    Plate([(-.036, 0), (.036, 0), (0, .285)], .016, Crimson, .005).Tip(90), Plate([(0, -.285), (.036, 0), (-.036, 0)], .016, Steel, .005).Tip(90), Lathe(10, Gold, .004, (.032, -.010), (.032, .010), (.014, .022)));

  // Cards -------------------------------------------------------------------------------------------------------

  private const double THICK = .016;
  private static (double, double)[] Outline(double w, double h) => [(w, h - .06), (w - .06, h), (-w + .06, h), (-w, h - .06), (-w, -h + .06), (-w + .06, -h), (w - .06, -h), (w, -h + .06)];

  /// <summary>What all of them have on the back, for a card that lies face down.</summary>
  private static Mesh Back() => Mesh.Of(
    Slab(Outline(.325, .485), .004, Navy, .001), Slab(Outline(.270, .430), .003, Deep, .001).Lift(.004), Plate(Star(8, .200, .080), .006, Brass, .001).Tip(-90).Lift(.0085), Plate(Star(4, .110, .040), .006, Cream, .001).Tip(-90).Lift(.0125));

  /// <summary>A picture in the color that the game wants, and some lines that say something.</summary>
  private static Mesh Face() {
    var m = Mesh.Of(Slab(Outline(.29, .20), .004, Tint, .001).Move(0, 0, -.22), Plate(Star(5, .10, .048), .006, Gold, .001).Tip(-90).Move(0, .006, -.22));
    foreach (var (z, w) in ((double, double)[])[(.09, .24), (.17, .20), (.25, .22), (.33, .13)]) m.Add(Slab([(w, .012), (-w, .012), (-w, -.012), (w, -.012)], .003, Straw, 0).Move(0, 0, z));
    return m;
  }

  /// <summary>Face up, with its middle at the origin: it turns over around the Z axis.</summary>
  private static Mesh Card() => Mesh.Of(Slab(Outline(.36, .52), THICK, Cream, .003, bevelBottom: true).Lift(-THICK / 2), Face().Lift(THICK / 2), Back().Roll(180).Lift(-THICK / 2));

  private static Mesh Deck() {
    var m = new Mesh();
    var dice = new Dice(6);
    for (var i = 0; i < 9; i++) m.Add(Slab(Outline(.36, .52), THICK, Cream, .003).Turn(dice.Jitter(3)).Move(dice.Jitter(.012), i * .0165, dice.Jitter(.012)));
    return m.Add(Back().Lift(.1485));
  }

  // Notebook ----------------------------------------------------------------------------------------------------

  private static Mesh NotebookPages() {
    var m = Mesh.Of(Box(1.10, .030, .78, Brick, .010), Box(1.02, .070, .72, Cream, .006).Lift(.028), Box(.050, .100, .785, Brick.Shade, .010).Move(-.540, 0, 0));
    // The last page somebody has written on.
    foreach (var (z, from, to) in ((double, double, double)[])[(-.250, -.40, .10), (-.160, -.40, .36), (-.090, -.40, .30), (-.020, -.40, .38), (.050, -.40, .22), (.150, -.40, .34), (.220, -.40, .05)])
      m.Add(Box(to - from, .003, .016, z < -.2 ? Brick : Ink.Light, 0).Move((from + to) / 2, .0975, z));
    return m;
  }

  /// <summary>It turns around the spine, which is at the origin, and lies on the pages towards +X.</summary>
  private static Mesh NotebookCover() => Mesh.Of(
    Box(1.10, .026, .78, Brick, .010).Move(.540, 0, 0), Plate(Star(8, .19, .085), .010, Gold, .003).Tip(-90).Move(.540, .028, 0), Box(.040, .008, .79, Gold, .002).Move(.920, .024, 0),
    Box(1.02, .004, .70, Straw.Light, 0).Move(.545, -.004, 0));
}
