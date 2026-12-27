using ModelForge.Kit;
using static ModelForge.Kit.Paints;
using static ModelForge.Kit.Shapes;

namespace ModelForge.Models;

/// <summary>
/// What hangs on the shelf of a player. Each medal is a thing of its own, to be told apart by its outline when it's as large as a
/// thumbnail: they look towards +Z, and hang from the origin, where the ring of the ribbon goes through theirs. They swing and
/// turn, so there is something on the back too.
/// </summary>
public static class Medals {
  /// <summary>How far below the ring a medal can get.</summary>
  private const double DEEP = -.46;

  public static IEnumerable<Model> All() {
    foreach (var (name, build) in ((string, Func<Mesh>)[])[
      ("out_of_the_box", OutOfTheBox), ("beginners_luck", BeginnersLuck), ("capital_gains", CapitalGains), ("monumental_ego", MonumentalEgo), ("no_hard_feelings", NoHardFeelings),
      ("chopping_board", ChoppingBoard), ("friends_in_high_places", FriendsInHighPlaces), ("no_tile_unturned", NoTileUnturned), ("tech_tree_hugger", TechTreeHugger), ("home_by_dinner", HomeByDinner),
      ("not_a_scratch", NotAScratch), ("nobody_got_hurt", NobodyGotHurt), ("back_to_the_drawing_board", BackToTheDrawingBoard), ("saturday_knight", SaturdayKnight), ("seven_day_itch", SevenDayItch),
      ("part_of_the_furniture", PartOfTheFurniture), ("identity_crisis", IdentityCrisis), ("wooden_spoon", WoodenSpoon), ("quack", Quack), ("nice_round_number", NiceRoundNumber), ("key", Boxes.Key),
    ]) yield return new Model("medals/" + name, build().Add(Eye())) { Grounded = false, Wash = .45, Reach = .12 };

    yield return new Model("medals/bar", Bar()) { Grounded = false, Wash = .3, Reach = .1 };
    foreach (var (name, stripes) in Ribbons) {
      yield return new Model("medals/strap_" + name, Strap(stripes)) { Grounded = false, Wash = 0 };
      yield return new Model("medals/tip_" + name, Tip(stripes)) { Grounded = false, Wash = .3, Reach = .1 };
    }
    yield return new Model("medals/peg", Peg()) { Grounded = false, Wash = .5, Reach = .12 };
    yield return new Model("medals/shelf", Shelf()) { Grounded = false, Wash = .7, Reach = .16 };
    yield return new Model("medals/shelf_end", ShelfEnd()) { Grounded = false, Wash = .7, Reach = .16 };
    yield return new Model("medals/pin", Pin()) { Grounded = false, Wash = .4, Reach = .1 };
  }

  // Cut from a plank, or turned ----------------------------------------------------------------------------------------

  private static Mesh Eye() => Torus(.026, .0095, Brass, 14, 6).Tip(90).Lift(-.013);

  /// <summary>A disc facing whoever is looking, with its middle at the origin.</summary>
  private static Mesh Disc(double r, double thick, Paint paint, double bevel = .010, int sides = 24) => Lathe(sides, paint, bevel, (r, 0), (r, thick)).Smooth(false).Tip(90).Move(0, 0, -thick / 2);

  private static Mesh Flat((double X, double Y)[] outline, double thick, Paint paint, double bevel = .010) => Plate(outline, thick, paint, bevel);

  private static (double X, double Y)[] Around((double X, double Y)[] outline, double x, double y, double size = 1, double turn = 0) {
    var (sin, cos) = Math.SinCos(turn * Math.PI / 180);
    return [.. outline.Select(p => (x + (((p.X * cos) - (p.Y * sin)) * size), y + (((p.X * sin) + (p.Y * cos)) * size)))];
  }

  private static (double X, double Y)[] Rounded(double w, double h, double cut) {
    var (x, y) = (w / 2, h / 2);
    return [(-x + cut, -y), (x - cut, -y), (x - (cut * .3), -y + (cut * .3)), (x, -y + cut), (x, y - cut), (x - (cut * .3), y - (cut * .3)), (x - cut, y), (-x + cut, y), (-x + (cut * .3), y - (cut * .3)), (-x, y - cut), (-x, -y + cut), (-x + (cut * .3), -y + (cut * .3))];
  }

  private static readonly (double X, double Y)[] _heart = [(0, -.170), (.100, -.075), (.170, .010), (.186, .080), (.150, .142), (.085, .156), (.030, .126), (0, .086), (-.030, .126), (-.085, .156), (-.150, .142), (-.186, .080), (-.170, .010), (-.100, -.075)];
  private static readonly (double X, double Y)[] _meeple = [(-.160, -.180), (-.050, -.180), (0, -.100), (.050, -.180), (.160, -.180), (.112, -.030), (.196, -.010), (.190, .050), (.080, .066), (.086, .150), (.044, .192), (-.044, .192), (-.086, .150), (-.080, .066), (-.190, .050), (-.196, -.010), (-.112, -.030)];

  // The medals ------------------------------------------------------------------------------------------------------------

  /// <summary>Somebody who can't wait to be on the table.</summary>
  private static Mesh OutOfTheBox() {
    var m = Mesh.Of(Flat(Around(_meeple, 0, -.176, .78), .080, Crimson, .016), Block(.300, .205, .170, Birch, .012).Lift(-.355), Block(.054, .207, .176, Straw, .004).Lift(-.355));
    foreach (var s in (int[])[-1, 1]) m.Add(Block(.125, .018, .160, Birch, .006).Move(.064, 0, 0).Roll(34).Scale(s, 1, 1).Move(s * .144, -.258, 0));
    // This side up.
    foreach (var s in (int[])[-1, 1]) m.Add(Flat(Around([(0, .040), (.034, 0), (.013, 0), (.013, -.036), (-.013, -.036), (-.013, 0), (-.034, 0)], s * .086, -.366), .180, Walnut, .003));
    return m;
  }

  private static Mesh BeginnersLuck() {
    var m = Mesh.Of(Tube(Curve(4, (0, -.215, 0), (.040, -.300, 0), (.105, -.365, 0), (.128, -.446, 0)), [.016, .016, .017, .017, .018, .018, .019, .020, .021, .022, .023, .025, .026], Pine, 7));
    foreach (var turn in (int[])[0, 90, 180, 270]) {
      var leaf = Around(_heart, 0, .092, .53);
      m.Add(Flat(leaf, .062, turn % 180 == 0 ? Leaf : Leaf.Light, .014).Roll(turn).Lift(-.215), Flat(Around(_heart, 0, .092, .30), .074, turn % 180 == 0 ? Moss : Moss.Light, .006).Roll(turn).Lift(-.215));
    }
    return m.Add(Disc(.026, .092, Gold, .008, 10).Lift(-.215), Block(.030, .046, .034, Brass, .006).Lift(-.064));
  }

  private static Mesh CapitalGains() {
    var m = Mesh.Of(
      Flat([(-.172, -.385), (.172, -.385), (.210, -.140), (.112, -.232), (0, -.070), (-.112, -.232), (-.210, -.140)], .090, Gold, .018),
      Flat([(-.150, -.360), (.150, -.360), (.142, -.210), (.080, -.128), (0, -.108), (-.080, -.128), (-.142, -.210)], .056, Crimson, .010),
      Block(.372, .078, .130, Brass, .014).Lift(-.402), Block(.340, .030, .140, Cream, .006).Lift(-.402));
    foreach (var (x, y, r) in ((double, double, double)[])[(0, -.058, .034), (-.214, -.130, .029), (.214, -.130, .029)]) m.Add(Ball(r, Gold.Light, 10, 6).Move(x, y, 0));
    foreach (var s in (int[])[-1, 1]) {
      m.Add(Rock(.036, .044, .020, 11, 5, Sea, .004, .05).Move(0, -.268, s * .046));
      foreach (var x in (double[])[-.110, .110]) m.Add(Rock(.024, .030, .016, 10, 7, Leaf, .003, .05).Move(x, -.302, s * .046));
    }
    return m;
  }

  /// <summary>A statue of whoever has built the column.</summary>
  private static Mesh MonumentalEgo() {
    var m = Mesh.Of(
      Flat(Around(_meeple, 0, -.106, .47), .070, Gold, .012),
      Block(.230, .034, .130, Granite, .008).Lift(-.204), Block(.150, .036, .110, Cream, .006).Lift(-.236),
      Lathe(12, Cream, .004, (.080, DEEP + .070), (.070, -.250)).Smooth(false),
      Block(.220, .036, .140, Cream, .008).Lift(DEEP + .060), Block(.300, .046, .160, Granite, .010).Lift(DEEP + .023));
    foreach (var s in (int[])[-1, 1]) m.Add(Disc(.038, .134, Cream, .008, 12).Move(s * .094, -.240, 0), Disc(.018, .144, Granite, .004, 8).Move(s * .094, -.240, 0));
    // The grooves are what makes it a column from afar.
    for (var i = 0; i < 12; i++) m.Add(Block(.014, .130, .010, Granite, 0).Move(0, -.322, .0755).Turn((i * 30) + 15));
    return m;
  }

  /// <summary>Broken, and mended with a plaster.</summary>
  private static Mesh NoHardFeelings() {
    (double X, double Y)[] crack = [(0, .086), (-.036, .036), (.034, -.012), (-.030, -.064), (.022, -.112), (0, -.170)];
    (double X, double Y)[] right = [(0, -.170), (.100, -.075), (.170, .010), (.186, .080), (.150, .142), (.085, .156), (.030, .126), .. crack[..^1]];
    (double X, double Y)[] left = [.. crack[..^1].Reverse(), (-.030, .126), (-.085, .156), (-.150, .142), (-.186, .080), (-.170, .010), (-.100, -.075), (0, -.170)];
    var plaster = Mesh.Of(Flat(Rounded(.250, .084, .034), .136, SkinTan, .008), Flat(Rounded(.084, .066, .008), .144, SkinFair, .004));
    foreach (var x in (double[])[-.094, -.070, .070, .094]) foreach (var y in (double[])[-.018, .018]) plaster.Add(Disc(.0065, .142, Clay, 0, 6).Move(x, y, 0));
    return Mesh.Of(
      Flat(Around(right, .012, -.250, 1.10, -4), .110, Crimson, .022), Flat(Around(left, -.012, -.250, 1.10, 4), .110, Crimson, .022), Block(.022, .062, .030, Brass, .004).Lift(-.052),
      Flat([(-.150, .085), (-.118, .124), (-.086, .128), (-.120, .098)], .118, Rose, .004).Move(-.012, -.250, 0), plaster.Roll(24).Move(.006, -.262, 0), Block(.150, .040, .034, Brass, .008).Lift(-.086));
  }

  /// <summary>Hangs from its handle, as in any kitchen where people know what they are doing.</summary>
  private static Mesh ChoppingBoard() {
    var m = Mesh.Of(Flat([(-.042, -.004), (.042, -.004), (.050, -.110), (.110, -.130), (.166, -.150), (.176, -.200), (.176, -.430), (.146, -.460), (-.146, -.460), (-.176, -.430), (-.176, -.200), (-.166, -.150), (-.110, -.130), (-.050, -.110)], .052, Birch, .012));
    foreach (var (x, y, w, turn) in ((double, double, double, double)[])[(-.080, -.390, .110, 12), (.060, -.420, .130, -6), (-.100, -.210, .080, -14), (-.070, -.330, .070, 8)]) m.Add(Block(w, .008, .056, Oak, 0).Roll(turn).Move(x, y, 0));
    var axe = Mesh.Of(
      Flat([(-.021, -.230), (.023, -.230), (.018, -.030), (.025, .150), (-.023, .150), (-.022, -.030)], .044, Walnut, .010), Block(.050, .070, .050, Crimson, .010).Lift(-.200),
      Hull(Steel, .005, (-.060, .130, -.028), (-.060, .130, .028), (-.060, .050, -.028), (-.060, .050, .028), (.040, .134, -.028), (.040, .134, .028), (.040, .046, -.028), (.040, .046, .028), (.100, .160, 0), (.100, .016, 0)),
      Hull(Steel.Light, .003, (.092, .156, -.010), (.092, .156, .010), (.092, .020, -.010), (.092, .020, .010), (.160, .200, 0), (.178, .088, 0), (.160, -.026, 0)));
    return m.Add(axe.Roll(-52).Move(-.030, -.278, .052));
  }

  /// <summary>All that one gets to see of a giant, from below.</summary>
  private static Mesh FriendsInHighPlaces() {
    var m = Mesh.Of(Flat([(-.052, DEEP), (.034, DEEP), (.074, -.426), (.082, -.372), (.076, -.318), (.106, -.262), (.124, -.206), (.098, -.166), (.020, -.146), (-.066, -.150), (-.118, -.184), (-.132, -.238), (-.112, -.296), (-.090, -.352), (-.094, -.420)], .086, SkinTan, .022));
    foreach (var (x, y, r) in ((double, double, double)[])[(-.092, -.108, .049), (-.012, -.082, .036), (.052, -.096, .032), (.104, -.126, .029), (.134, -.171, .025)]) m.Add(Disc(r, .084, SkinTan, .018, 10).Move(x, y, 0), Disc(r * .58, .098, SkinFair, .008, 8).Move(x, y - (r * .1), 0));
    m.Add(Flat(Around(Circle(1, 12), -.006, -.408, .052, 0), .100, SkinFair, .008), Flat([(-.100, -.200), (-.020, -.172), (.080, -.190), (.094, -.222), (.060, -.262), (-.030, -.246), (-.096, -.262)], .100, SkinFair, .008));
    // Somebody was standing there.
    return m.Add(Flat(Around(_meeple, .020, -.330, .22, -28), .112, Sea, .006), Block(.016, .060, .020, Brass, .004).Lift(-.040));
  }

  /// <summary>Known on one side, still covered on the other: when it turns, one sees both.</summary>
  private static Mesh NoTileUnturned() {
    (double X, double Y)[] diamond(double r) => [(0, -r), (r, 0), (0, r), (-r, 0)];
    var m = Mesh.Of(Flat(diamond(.214), .062, Oak, .012), Flat(diamond(.180), .020, Moss, .004).Move(0, 0, .030), Flat(diamond(.180), .020, Deep, .004).Move(0, 0, -.030));
    m.Add(Hull(Sea, .003, (-.120, -.052, .030), (0, -.172, .030), (.120, -.052, .030), (.050, -.070, .030), (-.040, -.044, .030), (-.112, -.052, .046), (0, -.164, .046), (.112, -.052, .046), (.050, -.074, .046), (-.040, -.048, .046)));
    m.Add(Hull(Granite, .004, (-.112, -.030, .034), (.040, -.030, .034), (-.040, .110, .040), (-.070, -.030, .090), (.004, -.030, .088)), Hull(Snow, .003, (-.074, .046, .042), (-.004, .046, .042), (-.040, .116, .046), (-.050, .044, .072), (-.026, .044, .070)));
    m.Add(Block(.020, .034, .020, Oak, .003).Move(.076, -.030, .044));
    foreach (var (y, r) in ((double, double)[])[(-.022, .046), (.014, .036), (.046, .026)]) m.Add(Lathe(7, Pine, 0, (r, 0), (0, r * 1.25)).Smooth(false).Scale(1, 1, .7).Move(.076, y, .050));
    // The other side looks like every tile that nobody has turned over yet.
    var back = Mesh.Of(Flat(Star(8, .094, .040), .012, Sky, .003), Flat(Star(4, .050, .020), .018, Cream, .003));
    foreach (var turn in (int[])[0, 90, 180, 270]) back.Add(Flat([(-.010, .118), (.010, .118), (0, .150)], .012, Sky, .002).Roll(turn));
    return m.Add(back.Move(0, 0, -.042)).Lift(-.244).Add(Block(.020, .030, .026, Brass, .004).Lift(-.038));
  }

  private static Mesh TechTreeHugger() {
    var m = Mesh.Of(
      Lathe(9, Oak, .008, (.098, DEEP), (.056, DEEP + .036), (.044, -.330), (.052, -.240)).Smooth(false),
      Rock(.150, .118, .092, 26, 4, Leaf, .010, .06).Lift(-.150), Rock(.104, .086, .080, 18, 9, Leaf, .008, .06).Move(-.112, -.196, .004), Rock(.104, .086, .080, 18, 5, Leaf, .008, .06).Move(.112, -.196, -.004), Rock(.086, .064, .074, 16, 6, Moss, .008, .06).Move(.030, -.092, .010));
    // What grows on it: one of them is still a bit green.
    foreach (var (x, y, r) in ((double, double, double)[])[(-.128, -.196, .040), (.010, -.180, .046), (.128, -.176, .038), (-.052, -.104, .034)]) foreach (var s in (int[])[-1, 1]) m.Add(Cog(r).Move(x, y, s * (.096 - (Math.Abs(x) * .09))));
    // And whoever loves it.
    foreach (var s in (int[])[-1, 1]) m.Add(Tube(Curve(4, (s * .052, -.336, -.040), (s * .070, -.338, .020), (s * .030, -.344, .066)), [.022, .022, .021, .021, .020, .020, .019, .019, .018], Crimson, 7), Ball(.021, Birch, 8, 5).Move(s * .016, -.346, .068));
    return m;
  }

  private static Mesh Cog(double r) {
    var teeth = new List<(double, double)>();
    for (var i = 0; i < 7; i++) foreach (var (turn, reach) in ((double, double)[])[(-16, .74), (-9, 1), (9, 1), (16, .74)]) teeth.Add((Math.Sin(((i * 360.0 / 7) + turn) * Math.PI / 180) * r * reach, Math.Cos(((i * 360.0 / 7) + turn) * Math.PI / 180) * r * reach));
    return Mesh.Of(Flat([.. teeth], .026, Gold, .005), Disc(r * .36, .032, Walnut, .003, 8));
  }

  /// <summary>A plate that is also a clock. It's eight, and the soup is getting cold.</summary>
  private static Mesh HomeByDinner() {
    var m = Mesh.Of(Disc(.200, .056, Cream, .014, 28), Disc(.184, .062, Deep, .004, 28), Disc(.164, .066, Cream, .004, 28), Disc(.134, .070, Snow, .004, 28));
    for (var i = 0; i < 12; i++) m.Add(Block(i % 3 == 0 ? .016 : .009, i % 3 == 0 ? .030 : .018, .072, Walnut, 0).Lift(.110).Roll(i * 30));
    var fork = Mesh.Of(Flat([(-.012, -.020), (.012, -.020), (.010, .086), (-.010, .086)], .016, Steel, .003), Flat([(-.030, .080), (.030, .080), (.032, .110), (-.032, .110)], .016, Steel, .003));
    foreach (var x in (double[])[-.025, 0, .025]) fork.Add(Block(.013, .056, .016, Steel, .003).Move(x, .130, 0));
    var knife = Mesh.Of(Flat([(-.013, -.020), (.013, -.020), (.012, .040), (-.012, .040)], .018, Crimson, .004), Flat([(-.012, .036), (.012, .036), (.020, .070), (.016, .118), (-.010, .132)], .014, Steel, .003));
    foreach (var s in (int[])[-1, 1]) m.Add(fork.Copy().Move(0, 0, s * .044), knife.Copy().Roll(120).Move(0, 0, s * .050), Disc(.018, .124, Brass, .004, 10));
    return m.Lift(-.254).Add(Block(.036, .040, .036, Brass, .008).Lift(-.040));
  }

  private static Mesh NotAScratch() {
    (double X, double Y)[] shape(double k) => [(0, -.215 * k), (.075 * k, -.160 * k), (.140 * k, -.070 * k), (.170 * k, .040 * k), (.176 * k, .180 * k), (.090 * k, .164 * k), (0, .196 * k), (-.090 * k, .164 * k), (-.176 * k, .180 * k), (-.170 * k, .040 * k), (-.140 * k, -.070 * k), (-.075 * k, -.160 * k)];
    var m = Mesh.Of(Flat(shape(1), .074, Steel, .014), Flat(shape(.82), .092, Teal, .010));
    // As good as new: one can see oneself in it.
    m.Add(Flat([(-.128, .056), (-.124, .132), (-.096, .134), (.104, -.066), (.050, -.130)], .096, Teal.Light, .002));
    foreach (var s in (int[])[-1, 1]) m.Add(Flat(Star(4, .096, .020), .020, Snow, .005).Move(.058, .062, s * .050), Flat(Star(4, .040, .010), .016, Snow, .003).Move(-.062, -.050, s * .050));
    return m.Lift(-.240).Add(Block(.030, .040, .034, Brass, .006).Lift(-.036));
  }

  private static Mesh NobodyGotHurt() {
    var m = Mesh.Of(
      Flat([(-.170, -.196), (-.150, -.152), (-.104, -.142), (-.066, -.172), (-.010, -.204), (.070, -.226), (.140, -.260), (.214, -.262), (.180, -.292), (.206, -.326), (.146, -.330), (.080, -.348), (.000, -.370), (-.076, -.350), (-.122, -.296), (-.140, -.232)], .078, Snow, .020),
      Flat([(-.162, -.206), (-.212, -.222), (-.160, -.232)], .040, Pumpkin, .006));
    foreach (var s in (int[])[-1, 1]) {
      // A wing on each side, both up.
      m.Add(Flat([(-.072, -.288), (-.066, -.180), (-.028, -.090), (.034, -.030), (.070, -.024), (.066, -.062), (.120, -.056), (.112, -.098), (.158, -.106), (.140, -.150), (.110, -.210), (.056, -.270)], .030, s > 0 ? Snow : Steel.Light, .008).Move(0, 0, s * .046), Ball(.013, Ink, 7, 4).Move(-.132, -.180, s * .036));
      foreach (var (x, y, w, turn) in ((double, double, double, double)[])[(.050, -.140, .110, 52), (.074, -.184, .096, 40), (.004, -.120, .090, 62)]) m.Add(Block(w, .008, .010, Steel, 0).Roll(turn).Move(x, y, s * .061));
    }
    m.Add(Tube(Curve(3, (-.190, -.222, .010), (-.182, -.280, .030), (-.150, -.336, .034)), [.007], Olive, 5));
    foreach (var (x, y, turn) in ((double, double, double)[])[(-.206, -.262, 60), (-.156, -.268, -56), (-.190, -.304, 46), (-.132, -.310, -62), (-.136, -.352, -20)]) m.Add(Flat([(0, -.032), (.015, 0), (0, .034), (-.015, 0)], .016, Leaf, .004).Roll(turn).Move(x, y, .032));
    return m.Add(Tube((0, -.024, 0), (.004, -.216, 0), .008, Brass, 6));
  }

  /// <summary>Plans for a better capital, with a better wall.</summary>
  private static Mesh BackToTheDrawingBoard() {
    var m = Mesh.Of(Flat(Rounded(.392, .300, .012), .036, Oak, .010), Flat([(-.172, -.126), (.142, -.126), (.176, -.092), (.176, .126), (-.172, .126)], .046, Deep, .003), Flat([(.1428, -.1232), (.1738, -.0922), (.144, -.096)], .054, Ice, .002));
    void Line(double x, double y, double w, double h) => m.Add(Block(w, h, .054, Ice, 0).Move(x, y, 0));
    foreach (var (x, y, w, h) in ((double, double, double, double)[])[(-.018, -.080, .240, .011), (-.130, -.036, .011, .096), (.094, -.036, .011, .096), (-.018, .006, .235, .011), (-.018, .048, .011, .076), (-.104, .022, .042, .030), (.068, .022, .042, .030), (-.018, -.050, .044, .054), (.140, .020, .008, .130), (.140, .086, .026, .008), (.140, -.046, .026, .008)]) Line(x, y, w, h);
    m.Add(Flat([(-.012, .086), (.052, .068), (-.012, .050)], .054, Ice, .002));
    foreach (var (x, y) in ((double, double)[])[(-.156, .110), (.160, .110), (-.156, -.110)]) m.Add(Disc(.013, .062, Crimson, .004, 8).Move(x, y, 0));
    var pencil = Lathe(6, Mustard, 0, (0, 0, Ink), (.010, .026, Birch), (.030, .080, Mustard), (.030, .300, Steel), (.032, .302, Steel), (.032, .330, Rose), (.028, .366)).Smooth(false);
    return m.Add(pencil.Roll(-38).Move(-.070, -.148, .060)).Lift(-.226).Add(Block(.090, .030, .046, Brass, .006).Lift(-.076), Block(.020, .050, .024, Brass, .004).Lift(-.046));
  }

  /// <summary>One of a set of thirty-two. The others are still looking for it.</summary>
  private static Mesh SaturdayKnight() {
    var m = Mesh.Of(
      Flat([(-.092, -.372), (-.086, -.322), (-.040, -.262), (-.016, -.226), (-.070, -.226), (-.122, -.252), (-.168, -.246), (-.186, -.212), (-.160, -.168), (-.118, -.116), (-.066, -.080), (-.050, -.034), (-.014, -.064), (.040, -.076), (.096, -.118), (.128, -.180), (.136, -.260), (.112, -.330), (.106, -.372)], .092, Crimson, .022),
      Lathe(16, Crimson, .010, (.150, DEEP), (.154, DEEP + .038), (.118, DEEP + .058), (.108, DEEP + .092)).Smooth(false).Scale(1, 1, .62), Lathe(16, Gold, .005, (.126, DEEP + .052), (.126, DEEP + .070)).Smooth(false).Scale(1, 1, .66));
    // Mane, bridle, and a look that has seen some openings.
    m.Add(Flat([(-.010, -.052), (.046, -.062), (.112, -.108), (.150, -.176), (.160, -.262), (.136, -.300), (.118, -.262), (.128, -.220), (.092, -.196), (.106, -.156), (.062, -.146), (.066, -.106), (.022, -.104)], .104, Gold, .010));
    foreach (var s in (int[])[-1, 1]) {
      m.Add(Ball(.015, Ink, 8, 5).Move(-.080, -.142, s * .046), Tube(Curve(3, (-.150, -.176, s * .050), (-.122, -.210, s * .052), (-.118, -.244, s * .050)), [.008], Gold, 5), Tube(Curve(3, (-.128, -.208, s * .052), (-.050, -.196, s * .054), (.040, -.236, s * .054)), [.008], Gold, 5));
      m.Add(Ball(.008, Ink, 6, 4).Move(-.166, -.212, s * .044));
    }
    return m.Add(Tube((0, -.024, 0), (-.010, -.070, 0), .009, Brass, 6));
  }

  private static Mesh SevenDayItch() {
    var m = Mesh.Of(Wordmark.Sign('7', .096, Pumpkin).Scale(.420, .400, 1).Lift(-.254));
    // It has been scratched a lot.
    foreach (var i in (int[])[-1, 0, 1]) m.Add(Flat([(-.007, -.052), (.007, -.050), (.004, .054), (-.004, .052)], .104, Walnut, 0).Roll(-24).Move(-.030 + (i * .026), -.350 + (i * .012), 0));
    foreach (var (x, y, r) in ((double, double, double)[])[(-.110, -.100, .017), (.040, -.112, .020), (.096, -.166, .015), (-.040, -.090, .012)]) m.Add(Disc(r, .108, Crimson, .005, 8).Move(x, y, 0), Disc(r * .4, .114, Rose, .002, 6).Move(x, y, 0));
    return m.Add(Block(.030, .036, .034, Brass, .006).Lift(-.040));
  }

  /// <summary>Nobody else is allowed to sit there.</summary>
  private static Mesh PartOfTheFurniture() {
    var m = Mesh.Of(
      Flat([(-.150, -.092), (-.080, -.060), (0, -.044), (.080, -.060), (.150, -.092), (.146, -.140), (.076, -.112), (0, -.100), (-.076, -.112), (-.146, -.140)], .046, Oak, .010).Move(0, 0, -.062),
      Block(.300, .036, .190, Oak, .010).Lift(-.306), Flat(Rounded(.268, .050, .018), .170, Crimson, .014).Lift(-.268));
    foreach (var s in (int[])[-1, 1]) {
      m.Add(Lathe(7, Oak, .004, (.017, DEEP), (.020, -.300), (.017, -.110)).Smooth(false).Move(s * .126, 0, -.062), Lathe(8, Oak, .004, (.015, DEEP), (.021, -.400), (.016, -.380), (.022, -.320)).Smooth(false).Move(s * .126, 0, .066));
      m.Add(Tube((s * .138, -.206, -.066), (s * .146, -.200, .076), .016, Oak, 6), Lathe(7, Oak, .003, (.012, -.300), (.015, -.206)).Smooth(false).Move(s * .140, 0, .060));
    }
    foreach (var x in (double[])[-.066, 0, .066]) m.Add(Block(.022, .170, .020, Birch, .005).Move(x, -.190, -.062));
    return m.Add(Tube((-.126, -.402, .066), (.126, -.402, .066), .010, Oak, 6), Tube((0, -.022, -.004), (0, -.062, -.050), .010, Brass, 6));
  }

  /// <summary>Two halves that don't agree about how the match is going.</summary>
  private static Mesh IdentityCrisis() {
    (double X, double Y)[] side = [(0, .150), (.090, .168), (.158, .140), (.182, .060), (.170, -.040), (.130, -.130), (.066, -.200), (0, -.222)];
    (double X, double Y)[] split = [(0, -.222), (.018, -.150), (-.016, -.080), (.018, -.010), (-.014, .070), (0, .150)];
    var m = Mesh.Of(Flat([.. side, .. split[1..^1]], .074, Pumpkin, .016), Flat([.. side.Select(p => (-p.X, p.Y)).Reverse(), .. split[1..^1].Reverse()], .074, Teal, .016));
    foreach (var s in (int[])[-1, 1]) {
      var z = s * .040;
      // Happy on the left, not so much on the right.
      m.Add(Arc(-.092, .024, .042, 200, 340, .013, true).Move(0, 0, z), Arc(.092, .046, .042, 20, 160, .013, true).Move(0, 0, z));
      m.Add(Flat([(-.112, -.060), (-.020, -.086), (-.022, -.142), (-.062, -.134), (-.096, -.102)], .014, Ink, .003).Move(0, 0, z), Flat([(.022, -.082), (.066, -.090), (.106, -.146), (.070, -.128), (.024, -.124)], .014, Ink, .003).Move(0, 0, z));
      m.Add(Flat([(.092, -.012), (.106, -.042), (.092, -.058), (.078, -.042)], .016, Sky, .003).Move(0, 0, z), Disc(.024, .014, Rose, .004, 10).Move(-.132, -.030, z));
    }
    foreach (var s in (int[])[-1, 1]) m.Add(Flat([(s * .168, .070), (s * .214, .040), (s * .200, -.044), (s * .222, -.110), (s * .176, -.078), (s * .166, .000)], .022, Crimson, .005).Move(0, 0, -.018));
    return m.Lift(-.226).Add(Block(.030, .058, .036, Brass, .006).Lift(-.053));
  }

  /// <summary>A stroke around a point, from an angle to another: <paramref name="up"/> or down it's the lid of an eye.</summary>
  private static Mesh Arc(double x, double y, double r, double from, double to, double thick, bool up) {
    var path = Enumerable.Range(0, 7).Select(i => (from + ((to - from) * i / 6)) * Math.PI / 180).Select(a => new V3(x + (r * Math.Cos(a)), y + ((up ? -1 : 1) * r * Math.Sin(a)), 0)).ToArray();
    return Tube(path, [thick], Ink, 6);
  }

  /// <summary>For whoever comes last. Somebody has carved a heart in it.</summary>
  private static Mesh WoodenSpoon() {
    // The bowl is an egg with the small end at the handle.
    (double X, double Y)[] egg(double k, double lift = 0) => [.. Enumerable.Range(0, 18).Select(i => i * Math.Tau / 18).Select(a => (Math.Sin(a) * k * (.112 - (.022 * Math.Cos(a))), -.350 + lift + (Math.Cos(a) * k * .132)))];
    var m = Mesh.Of(
      Flat([(-.020, -.240), (.020, -.240), (.017, -.110), (.026, -.050), (.030, -.022), (.018, -.002), (-.018, -.002), (-.030, -.022), (-.026, -.050), (-.017, -.110)], .044, Birch, .012),
      Flat(egg(1), .060, Birch, .016), Flat(egg(.78), .064, Oak, .004), Flat(egg(.66, -.012), .068, Birch.Shade, .003));
    return m.Add(Flat(Around(_heart, 0, -.360, .30), .084, Crimson, .010), Block(.046, .012, .052, Crimson, .003).Lift(-.082), Block(.044, .012, .052, Crimson, .003).Lift(-.106));
  }

  private static Mesh Quack() {
    var m = Mesh.Of(
      Ball(1, Gold, 14, 8).Scale(.172, .104, .100).Move(.024, -.352, 0), Hull(Gold, .010, (.120, -.330, .050), (.120, -.330, -.050), (.150, -.400, .040), (.150, -.400, -.040), (.222, -.252, 0), (.190, -.300, .030), (.190, -.300, -.030)),
      Ball(.092, Gold, 14, 9).Move(-.078, -.206, 0), Lathe(12, Gold, 0, (.070, -.310), (.060, -.250)).Move(-.060, 0, 0),
      Hull(Pumpkin, .006, (-.150, -.200, .042), (-.150, -.200, -.042), (-.150, -.240, .040), (-.150, -.240, -.040), (-.226, -.206, .022), (-.226, -.206, -.022), (-.218, -.226, .020), (-.218, -.226, -.020)));
    foreach (var s in (int[])[-1, 1]) {
      m.Add(Ball(.021, Snow, 9, 6).Move(-.118, -.180, s * .066), Ball(.013, Ink, 8, 5).Move(-.126, -.178, s * .080));
      m.Add(Flat([(-.030, -.330), (.046, -.306), (.122, -.292), (.110, -.336), (.082, -.350), (.076, -.376), (.024, -.392), (-.022, -.374)], .030, Mustard, .010).Move(0, 0, s * .088));
    }
    // It takes itself seriously.
    foreach (var s in (int[])[-1, 1]) m.Add(Flat([(0, .010), (s * .042, .028), (s * .042, -.028), (0, -.010)], .030, Crimson, .006).Move(-.074, -.292, .070));
    return m.Add(Ball(.014, Crimson, 8, 5).Move(-.074, -.292, .076), Tube(Curve(3, (0, -.024, 0), (.006, -.070, 0), (-.050, -.118, 0)), [.009], Brass, 6));
  }

  private static Mesh NiceRoundNumber() {
    const double R = .124, TUBE = .076;
    var glaze = Torus(R, TUBE * 1.05, Rose, 40, 26).Tip(90);
    // The icing runs down a little here and there.
    glaze.Polys.RemoveAll(poly => poly.Center is var c && c.Z < .030 + (.018 * Math.Sin(5 * Math.Atan2(c.Y, c.X))) + (.012 * Math.Sin(9 * Math.Atan2(c.Y, c.X))));
    // It's as thick as icing has to be, also where it ends.
    glaze.Lined(p => { var ring = new V3(p.X, p.Y, 0).Unit * R; return ring + ((p - ring) * .93); }, p => p.Light);
    var m = Mesh.Of(Torus(R, TUBE, Adobe, 30, 12).Tip(90), glaze);
    var dice = new Dice(12);
    Paint[] colors = [Cream, Sea, Gold, Leaf.Light, Crimson];
    for (var i = 0; i < 22; i++) {
      double around = (i * 137.5 * Math.PI / 180) + dice.Jitter(.1), over = dice.Jitter(.9);
      var reach = R + (TUBE * 1.06 * Math.Sin(over));
      m.Add(Block(.032, .011, .011, colors[i % colors.Length], .002).Roll(dice.Range(0, 180)).Tip(-Math.Sin(around) * over * 50).Move(Math.Cos(around) * reach, Math.Sin(around) * reach, TUBE * 1.05 * Math.Cos(over)));
    }
    return m.Lift(-.244).Add(Block(.026, .040, .030, Brass, .005).Lift(-.044));
  }

  // What they hang from ---------------------------------------------------------------------------------------------------

  /// <summary>Stripes of a ribbon, from the left to the right: how wide, and whether they have the color that the game wants.</summary>
  private static readonly (string Name, (double Width, bool Tinted)[] Stripes)[] Ribbons = [
    ("a", [(.054, true), (.042, false), (.054, true)]), ("b", [(.020, false), (.110, true), (.020, false)]), ("c", [(.024, true), (.016, false), (.070, true), (.016, false), (.024, true)]),
  ];
  private const double WIDE = .150, THIN = .014, POINT = .072;

  /// <summary>One unit of ribbon, downwards: the game stretches it to the length it needs.</summary>
  private static Mesh Strap((double Width, bool Tinted)[] stripes) {
    var m = new Mesh();
    var x = -WIDE / 2;
    foreach (var (width, tinted) in stripes) {
      m.Add(Hull(tinted ? Tint : Cream, 0, (x, 0, THIN / 2), (x + width, 0, THIN / 2), (x, 0, -THIN / 2), (x + width, 0, -THIN / 2), (x, -1, THIN / 2), (x + width, -1, THIN / 2), (x, -1, -THIN / 2), (x + width, -1, -THIN / 2)));
      x += width;
    }
    return m;
  }

  /// <summary>Where a ribbon ends: folded to a point, with a ring for the medal at the origin.</summary>
  private static Mesh Tip((double Width, bool Tinted)[] stripes) {
    const double TOP = POINT + .030, NARROW = .22;
    var m = new Mesh();
    var x = -WIDE / 2;
    foreach (var (width, tinted) in stripes) {
      var (a, b) = (x, x + width);
      m.Add(Hull(tinted ? Tint : Cream, 0, (a, TOP, THIN / 2), (b, TOP, THIN / 2), (a, TOP, -THIN / 2), (b, TOP, -THIN / 2), (a * NARROW, .030, THIN / 2), (b * NARROW, .030, THIN / 2), (a * NARROW, .030, -THIN / 2), (b * NARROW, .030, -THIN / 2)));
      x += width;
    }
    return m.Add(Block(.058, .022, .034, Brass, .006).Lift(.032), Torus(.020, .0075, Brass, 12, 6).Tip(90).Turn(90));
  }

  /// <summary>The top of a medal, with the hook that goes over the peg: the origin is where it rests.</summary>
  private static Mesh Bar() => Mesh.Of(Block(.190, .030, .034, Brass, .008).Lift(-.046), Block(.206, .012, .026, Gold, .004).Lift(-.046), Torus(.030, .0085, Brass, 14, 6).Tip(90).Lift(-.008), Ball(.013, Gold, 8, 5).Move(-.098, -.046, 0), Ball(.013, Gold, 8, 5).Move(.098, -.046, 0));

  /// <summary>Turned, and driven into the board a little upwards. What hangs from it is at the origin.</summary>
  private static Mesh Peg() => Lathe(14, Birch, .004, (.034, -.076), (.034, -.066), (.017, -.050), (.015, .010), (.018, .026), (.034, .040), (.036, .054), (.024, .068)).Tip(90).Map(p => p + new V3(0, (p.Z * .16) - .016, 0));

  /// <summary>How tall the board is, and where its two rows of pegs are, from the top.</summary>
  private const double TALL = 1.560;

  /// <summary>One unit of the board along X: planks, with a ledge above that keeps the dust away. The game stretches it.</summary>
  private static Mesh Shelf() {
    var m = new Mesh();
    void Plank(double top, double bottom, double back, double front, Paint paint, double cut) {
      (double Z, double Y)[] profile = [(back, bottom), (back, top), (front - cut, top), (front, top - cut), (front, bottom + cut), (front - cut, bottom)];
      var bar = new Mesh();
      for (var i = 0; i < profile.Length; i++) {
        var (a, b) = (profile[i], profile[(i + 1) % profile.Length]);
        var edge = i is 2 or 4;
        bar.Polys.Add(new Poly([(-.5, a.Y, a.Z), (-.5, b.Y, b.Z), (.5, b.Y, b.Z), (.5, a.Y, a.Z)], edge && i == 2 ? paint.Edge : edge ? paint.Shade : paint));
      }
      m.Add(bar.Outward());
    }
    // Four planks: no two of them come from the same tree.
    double[] seams = [-.040, -.420, -.790, -1.160, -TALL + .040];
    Paint[] woods = [Walnut, Walnut.Shade, Walnut, Walnut.Shade];
    for (var i = 0; i + 1 < seams.Length; i++) Plank(seams[i], seams[i + 1], -.150, -.076, woods[i], .008);
    Plank(0, -.050, -.150, .064, Walnut, .010);
    Plank(-.050, -.072, -.146, -.020, Brass, .004);
    Plank(-TALL + .052, -TALL, -.146, -.030, Walnut, .010);
    return m;
  }

  /// <summary>What closes the board on the right; on the left it's the same, seen in a mirror.</summary>
  private static Mesh ShelfEnd() {
    var m = Mesh.Of(Box(.070, TALL + .024, .200, Walnut, .012).Move(.035, -TALL - .012, -.060), Box(.090, .052, .250, Walnut, .010).Move(.040, -.052, -.030));
    foreach (var y in (double[])[-.110, -TALL + .030]) m.Add(Box(.080, .070, .206, Brass, .006).Move(.036, y - .035, -.060), Ball(.011, Gold.Light, 8, 5).Move(.036, y, .046));
    return m;
  }

  /// <summary>A little star to stick on something: here somebody has won.</summary>
  private static Mesh Pin() => Mesh.Of(Disc(.130, .040, Brass, .012, 16), Disc(.106, .050, Crimson, .006, 16), Flat(Star(5, .098, .046), .070, Gold, .012));
}
