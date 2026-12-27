using ModelForge.Kit;
using static ModelForge.Kit.Paints;
using static ModelForge.Kit.Shapes;
using static ModelForge.Models.Parts;

namespace ModelForge.Models;

/// <summary>
/// From a stall with a blanket next to it to the hall where all roads lead: more stalls, a sign, a wagon that has come from afar, a roof for
/// everybody, a floor for those who count, and a tower with the coin that one sees from the next city.
/// </summary>
public static partial class Workshops {
  private static Mesh Market(int level, Model plan) {
    var m = new Mesh();
    // The square: sand at first, then flagstones. A road goes through below it.
    if (level < 3) m.Add(Slab([.. Circle(1, 12).Select((p, i) => (p.X * (At(level, .300, .360) + (i % 3 * .014)), p.Y * (At(level, .270, .330) + (i % 2 * .018))))], .024, Sand, .004).Move(.010, 0, .010));
    else {
      m.Add(Box(.820, .024, At(level, 0, 0, .740, .780, .820), Sand, .007));
      foreach (var (x, z) in ((double, double)[])[(-.27, .26), (-.10, .32), (.05, .22), (.24, .31), (.33, .10), (.30, -.32), (-.33, .02)]) m.Add(Box(.100, .006, .080, Sand.Light, 0).Turn(x * 40).Move(x, .021, z));
    }
    const double floor = .022;

    // The first stall never moves far; the second looks the other way.
    var hall = level >= 5;
    m.Add(Shop(.270, .200, 5, Crimson, Mustard, Leaf).Move(At(level, -.070, -.160, -.215, -.220, -.200), floor, At(level, -.110, -.150, -.175, -.180, .225)));
    if (level >= 2) m.Add(Shop(At(level, 0, .230, .250, .250, .260), .190, 5, Violet, Teal, Coral).Turn(90).Move(At(level, 0, .180, .225, .230, .245), floor, At(level, 0, -.100, -.130, -.130, -.195)));

    if (level <= 2) m.Add(Blanket(level).Move(At(level, .110, .020), floor, At(level, .115, .175)));
    if (level is 3 or 4) m.Add(CoinSign(At(level, 0, 0, .400, .500), .082 + (level * .003)).Move(.040, floor, -.310));
    if (level >= 4) m.Add(Wagon().Turn(At(level, 0, 0, 0, 40, 45)).Move(At(level, 0, 0, 0, .210, .255), floor, At(level, 0, 0, 0, .215, .255)));
    if (hall) m.Add(MarketHall(level).Move(-.110, floor, -.120));

    // What has been unloaded, and what has been earned.
    if (level >= 2) m.Add(Crate(.084).Turn(12).Move(At(level, 0, .255, -.330, -.335, -.350), floor, At(level, 0, .110, .080, .080, .020)));
    if (level >= 3) m.Add(Crate(.068).Turn(-20).Move(At(level, 0, 0, -.255, -.260, -.345), At(level, 0, 0, floor, floor, floor + .084), At(level, 0, 0, .140, .140, .024)), Barrel(.044, .100).Move(At(level, 0, 0, .310, .345, .365), floor, At(level, 0, 0, .160, .060, .035)));
    if (level >= 3) m.Add(Basket().Move(At(level, 0, 0, -.030, -.075, .015), floor, At(level, 0, 0, .205, .225, .345)));
    if (level >= 5) foreach (var (x, z, count) in ((double, double, int)[])[(.060, .275, level - 3), (.105, .310, level - 4), (.040, .325, level - 5)]) m.Add(Pile(count).Move(x, floor, z));
    return m;
  }

  /// <summary>Stall under striped cloth, with three boxes of something colorful on its counter.</summary>
  private static Mesh Shop(double w, double d, int stripes, params Paint[] goods) {
    var m = Mesh.Of(Box(w * .94, .080, d * .56, Oak, .006).Move(0, 0, d * .10), Awning(w * 1.10, d * 1.22, .250, .196, stripes));
    foreach (var s in (int[])[-1, 1]) m.Add(Post(s * w * .50, d * .53, .200, .020, foot: 0), Post(s * w * .50, -d * .53, .250, .020, foot: 0));
    for (var i = 0; i < goods.Length; i++) {
      var x = (i - ((goods.Length - 1) / 2.0)) * w * .30;
      m.Add(Box(w * .26, .020, d * .36, Birch, .003).Move(x, .078, d * .16));
      foreach (var (dx, dz) in ((double, double)[])[(-.017, -.012), (.017, -.010), (0, .016)]) m.Add(Ball(.018, goods[i], 6, 4).Move(x + dx, .106, (d * .16) + dz));
    }
    return m;
  }

  /// <summary>Somebody has spread out on the ground whatever there was at home.</summary>
  private static Mesh Blanket(int level) {
    var m = Mesh.Of(Box(.230, .008, .170, Tint, .002), Box(.200, .010, .140, Cream, .002), Box(.176, .012, .116, Tint, .002));
    m.Add(Pot(Teal).Move(-.060, .010, -.024), Pot(Coral).Scale(.8).Move(-.014, .010, .030), Basket().Scale(.72).Move(.058, .010, -.010));
    return m.Turn(level == 1 ? 18 : -8);
  }

  private static Mesh Pot(Paint paint) => Lathe(8, paint, .003, (.018, 0), (.034, .026), (.022, .056), (.014, .064), (.022, .076));

  private static Mesh Basket() => Mesh.Of(Lathe(9, Birch, .003, (.042, 0), (.058, .030), (.044, .058)), Ball(.022, Pumpkin, 6, 4).Move(-.015, .066, 0), Ball(.022, Crimson, 6, 4).Move(.020, .068, .010), Ball(.020, Leaf, 6, 4).Move(.002, .070, -.024));

  /// <summary>Coins on each other, not too tidy.</summary>
  private static Mesh Pile(int count) {
    var m = new Mesh();
    for (var i = 0; i < count; i++) m.Add(Lathe(9, i % 2 == 0 ? Gold : Gold.Light, 0, (.028, 0), (.028, .013)).Move((i * 7 % 3 - 1) * .004, i * .014, (i * 5 % 3 - 1) * .004));
    return m;
  }

  /// <summary>Star coin on a post, turned to the player: this is where the money is.</summary>
  private static Mesh CoinSign(double h, double r) => Mesh.Of(Post(0, 0, h - (r * .6), .026, foot: 0), Coin(r).Turn(45).Lift(h + (r * .2)));

  private static Mesh Coin(double r) => Mesh.Of(Lathe(16, Gold, .007, (r, -.014), (r, .014)).Tip(90), Plate(Star(5, r * .62, r * .30), .042, Brass, .004));

  /// <summary>Covered wagon that has come from afar, its front towards +Z.</summary>
  private static Mesh Wagon() {
    var m = Mesh.Of(Box(.130, .046, .220, Oak, .006).Lift(.052), Box(.142, .012, .230, Walnut, .003).Lift(.094));
    // Cloth over three hoops, in the stripes of the owner.
    for (var i = 0; i < 5; i++) {
      double z0 = -.112 + (i * .044), z1 = z0 + .044;
      m.Add(Loft([Arc(z0), Arc(z1)], i % 2 == 0 ? Tint : Cream));
    }
    foreach (var x in (int[])[-1, 1]) foreach (var z in (double[])[-.070, .076]) m.Add(Lathe(10, Walnut, .003, (.048, 0), (.046, .014)).Roll(x * -90).Move(x * .066, .048, z), Lathe(6, Brass, 0, (.014, .004), (.012, .020)).Roll(x * -90).Move(x * .066, .048, z));
    foreach (var x in (int[])[-1, 1]) m.Add(Beam((x * .040, .062, .110), (x * .030, .020, .210), .012, Walnut, 0));
    return m.Add(Crate(.050).Move(-.022, .098, .086), Sack(.8).Move(.034, .098, .088));

    static V3[] Arc(double z) => [.. Enumerable.Range(0, 8).Select(i => { var a = Math.PI * i / 7; return new V3(Math.Cos(a) * .074, .100 + (Math.Sin(a) * .100), z); })];
  }

  /// <summary>Open arches below, a floor with windows above, and the tower: it grows from a roof to the pride of the city.</summary>
  private static Mesh MarketHall(int level) {
    const double W = .400, D = .360, ARCH = .190;
    var m = new Mesh();
    foreach (var (x, z) in ((double, double)[])[(-.5, .5), (0, .5), (.5, .5), (.5, 0), (.5, -.5), (-.5, -.5)]) m.Add(Box(.050, ARCH, .050, Granite.Light, .006).Move(x * (W - .050), 0, z * (D - .050)), Box(.062, .022, .062, Granite, .004).Move(x * (W - .050), 0, z * (D - .050)));
    m.Add(Box(W - .120, ARCH - .020, D - .120, Mud, 0).Move(-.010, 0, -.010), Box(W + .010, .034, D + .010, Granite, .006).Lift(ARCH - .010));
    // Something glows between the pillars: it's open until late.
    foreach (var s in (int[])[-1, 1]) m.Add(Block(.086, .080, .010, GlowWindow, 0).Move((s * .088) - .006, .078, (D / 2) - .066), Block(.010, .080, .072, GlowWindow, 0).Move((W / 2) - .066, .078, (s * .078) - .006));
    var y = ARCH + .022;
    if (level >= 6) {
      // The floor for those who count.
      const double UP = .130;
      m.Add(Box(W - .030, UP, D - .030, Cream, .006).Lift(y), Block(W - .016, .015, D - .016, Walnut, .003).Lift(y + .010), Block(W - .016, .015, D - .016, Walnut, .003).Lift(y + UP - .006));
      for (var i = 0; i < 4; i++) m.Add(Box(.014, UP, .010, Walnut, 0).Move((i - 1.5) * (W - .044) / 3, y, (D / 2) - .012), Box(.010, UP, .014, Walnut, 0).Move((W / 2) - .012, y, (i - 1.5) * (D - .044) / 3));
      for (var i = -1; i <= 1; i++) m.Add(Pane(.046, .054).Move(i * (W - .044) / 3, y + .066, (D / 2) - .012), Pane(.046, .054).Turn(90).Move((W / 2) - .012, y + .066, i * (D - .044) / 3));
      y += UP;
    }
    m.Add(StripedRoof(W + .060, .140, D + .060, 4).Lift(y + .004));
    if (level < 7) return m.Add(Coin(.056).Turn(45).Move(0, y + .204, 0), Post(0, 0, .060, .020, foot: y + .126));

    // The tower, with the coin on the sides that everybody sees.
    var (tw, high) = (.150, level == 7 ? .260 : .365);
    m.Add(Box(tw, high, tw, Cream, .008).Lift(y), Block(tw + .020, .022, tw + .020, Granite, .005).Lift(y + high), Block(tw + .012, .014, tw + .012, Walnut, .003).Lift(y + high - .118));
    m.Add(Fronts(() => Coin(.050), tw / 2, 0, y + high - .056));
    if (level == 7) return m.Add(Pyramid(tw + .066, .130, tw + .066, Tint, .010, .010).Lift(y + high + .010), Ball(.018, Gold, 8, 5).Lift(y + high + .146));
    // At the end it gets a cap of gold, and flags on all corners.
    m.Add(Box(tw - .030, .050, tw - .030, GlowWindow, 0).Lift(y + high + .010));
    foreach (var (x, z) in ((int, int)[])[(1, 1), (-1, 1), (1, -1), (-1, -1)]) m.Add(Box(.020, .056, .020, Walnut, 0).Move(x * (tw - .024) / 2, y + high + .008, z * (tw - .024) / 2));
    m.Add(Lathe(12, Tint, .005, (.104, 0), (.108, .014), (.094, .058), (.056, .094), (.016, .112)).Lift(y + high + .062), Ball(.020, Gold, 8, 5).Lift(y + high + .180));
    foreach (var (x, z) in ((int, int)[])[(1, 1), (-1, 1), (1, -1)]) m.Add(Streamer(.150, .100, .056).Move(x * (W / 2), y + .010, z * (D / 2)));
    return m;
  }
}
